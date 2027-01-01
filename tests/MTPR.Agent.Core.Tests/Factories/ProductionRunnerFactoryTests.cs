using System.Globalization;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Factories;

/// <summary>
/// Runs the agent as it is assembled in production with the production options. The language model and the commands are scripted.
/// </summary>
public sealed class ProductionRunnerFactoryTests : WorkspaceTestBase
{
    private const string secret = "sk-live-1234567890";
    private const string passedTests = "Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3";

    private readonly SpyAgentLogger logger = new();
    private readonly RecordingApprovalService approval = new();
    private readonly RecordingAuditLog audit = new();

    private string workspace => PathOf("workspace");

    [Fact]
    public async Task RunAsync_Should_ReportWhatTheRunUsed_AndAuditEveryStep()
    {
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"notes.md","content":"# Notes"}""")),
            respond("Done."));
        var pricing = new PricingOptions(new Dictionary<string, ModelPrice> { ["m"] = new(10m, 30m) });
        var runner = createRunner(model, new ProductionOptions(pricing: pricing, auditLog: audit), maxIterations: 2);

        var actual = await runner.RunAsync(new AgentTask("Write the notes."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        File.ReadAllText(Path.Combine(workspace, "notes.md")).Should().Be("# Notes");

        var report = actual.Report!;

        report.ModelCalls.Should().Be(2);
        report.PromptTokens.Should().Be(200);
        report.CompletionTokens.Should().Be(40);
        report.Cost.Should().Be(0.0032m);
        report.ToolCalls.Should().Be(1);
        report.Tools.Should().ContainSingle().Which.Tool.Should().Be("write_file");
        logger.Events.TakeLast(2).Select(agentEvent => agentEvent.Kind).Should().Equal(AgentEventKind.UsageReported, AgentEventKind.RunCompleted);
        logger.Events[^2].Message.Should().StartWith("2 model call(s), 200 + 40 tokens, 0.0032 USD; 1 tool call(s), ");

        // The user was asked once, by the tool itself, as without the production options.
        approval.Requests.Should().Equal(("write_file", "Write 7 characters to 'notes.md'."));
        audit.Kinds.Should().ContainInOrder(
            "event.RunStarted",
            "event.ModelRequested",
            "model.called",
            "event.ToolStarted",
            "approval.answered",
            "tool.called",
            "event.ToolCompleted",
            "model.called",
            "run.completed",
            "event.UsageReported",
            "event.RunCompleted");
        audit.Entries.Select(entry => entry.Run).Distinct().Should().ContainSingle();
        audit.Only("tool.called").Data["decision"]!.GetValue<string>().Should().Be("Ask");
        audit.Only("approval.answered").Data["decidedBy"]!.GetValue<string>().Should().Be("user");
    }

    [Fact]
    public async Task RunAsync_Should_NotChangeWhatARuleDenies_AndTellTheModelSo()
    {
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"docs/a.md","content":"x"}""")),
            respond("Done."));
        var permissions = new PermissionOptions(PermissionMode.Autonomous, [PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "docs/**")]);
        var runner = createRunner(model, new ProductionOptions(permissions, auditLog: audit), maxIterations: 2);

        await runner.RunAsync(new AgentTask("Write the documentation."), TestContext.Current.CancellationToken);

        File.Exists(Path.Combine(workspace, "docs", "a.md")).Should().BeFalse();
        approval.Requests.Should().BeEmpty();
        model.Conversations[1][^1].Content.Should().Contain("The permissions do not allow this call. The rule 'deny write access on 'docs/**'' describes the call.");
        logger.Events.Should().Contain(agentEvent => agentEvent.Kind == AgentEventKind.PermissionDenied && agentEvent.Iteration == 1);
        audit.Only("tool.called").Data["status"]!.GetValue<string>().Should().Be("Denied");
    }

    [Theory]
    [InlineData(PermissionDecision.Deny, 0)]
    [InlineData(PermissionDecision.Ask, 1)]
    public async Task RunAsync_Should_FollowTheRuleForAFile_ThatAnUpgradeFindsByItself(PermissionDecision decision, int questions)
    {
        const string property = "<Project><PropertyGroup><SerilogVersion>{0}</SerilogVersion></PropertyGroup></Project>";
        var model = new StubLanguageModel(
            respond(toolCall("update_package", """{"name":"Serilog","version":"3.1.1"}""")),
            respond("Done."));
        var permissions = new PermissionOptions(PermissionMode.AcceptEdits, [PermissionRule.ForAccess(ToolAccess.Write, decision, "eng/**")]);
        var runner = createRunner(model, new ProductionOptions(permissions, auditLog: audit), maxIterations: 2);
        var versions = Path.Combine(workspace, "eng", "Versions.props");
        Directory.CreateDirectory(Path.GetDirectoryName(versions)!);
        await File.WriteAllTextAsync(versions, string.Format(CultureInfo.InvariantCulture, property, "3.1.0"), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "App.csproj"),
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Serilog" Version="$(SerilogVersion)" /></ItemGroup></Project>""",
            TestContext.Current.CancellationToken);

        await runner.RunAsync(new AgentTask("Upgrade Serilog."), TestContext.Current.CancellationToken);

        var isDenied = decision == PermissionDecision.Deny;

        // The call names the package alone. Without a look at the files, the mode would let it change the one that the rule protects.
        File.ReadAllText(versions).Should().Be(string.Format(CultureInfo.InvariantCulture, property, isDenied ? "3.1.0" : "3.1.1"));
        approval.Requests.Should().HaveCount(questions);
        model.Conversations[1][^1].Content.Should().Contain(
            isDenied
                ? "The permissions do not allow this call. The rule 'deny write access on 'eng/**'' describes 'eng/Versions.props', which the call would change."
                : "Changed package 'Serilog' from 3.1.0 to 3.1.1 in eng/Versions.props.");
        audit.Only("tool.called").Data["status"]!.GetValue<string>().Should().Be(isDenied ? "Denied" : "Succeeded");
    }

    [Theory]
    [InlineData(PermissionMode.Default, true, 1)]
    [InlineData(PermissionMode.AcceptEdits, true, 0)]
    [InlineData(PermissionMode.Automatic, true, 0)]
    [InlineData(PermissionMode.Autonomous, true, 0)]
    [InlineData(PermissionMode.ReadOnly, false, 0)]
    public async Task RunAsync_Should_LetTheModeDecideWhetherAChangeAsksTheUser(PermissionMode mode, bool written, int questions)
    {
        var model = new StubLanguageModel(respond(toolCall("write_file", """{"path":"a.txt","content":"x"}""")));
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(mode)), maxIterations: 1);

        await runner.RunAsync(new AgentTask("Write a file."), TestContext.Current.CancellationToken);

        File.Exists(Path.Combine(workspace, "a.txt")).Should().Be(written);
        approval.Requests.Should().HaveCount(questions);
    }

    [Theory]
    [InlineData(PermissionMode.AcceptEdits, 0)]
    [InlineData(PermissionMode.Automatic, 1)]
    public async Task RunAsync_Should_AskBeforeAFileIsDeleted_When_TheModeIsAutomatic(PermissionMode mode, int questions)
    {
        var file = Path.Combine(workspace, "a.txt");
        var model = new StubLanguageModel(respond(toolCall("delete_file", """{"path":"a.txt"}""")));
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(mode)), maxIterations: 1);
        Directory.CreateDirectory(workspace);
        await File.WriteAllTextAsync(file, "content", TestContext.Current.CancellationToken);

        await runner.RunAsync(new AgentTask("Delete a file."), TestContext.Current.CancellationToken);

        approval.Requests.Should().HaveCount(questions);
        File.Exists(file).Should().BeFalse();
    }

    [Theory]
    [InlineData("docs/hooks/pre-commit")]
    [InlineData(".git::$INDEX_ALLOCATION/hooks/pre-commit")]
    [InlineData(".git:$I30:$INDEX_ALLOCATION/hooks/pre-commit")]
    [InlineData("GIT~1/hooks/pre-commit")]
    [InlineData(".git./hooks/pre-commit")]
    public async Task RunAsync_Should_NotWriteIntoTheDataOfGit_WhicheverNameTheCallHasForIt(string path)
    {
        // The first name leads through a link. The others are names that Windows has for the directory '.git' itself, and names of other directories elsewhere.
        var hooks = Path.Combine(workspace, ".git", "hooks");
        var link = Path.Combine(workspace, "docs", "hooks");
        var model = new StubLanguageModel(respond(toolCall("write_file", $$"""{"path":"{{path}}","content":"x"}""")));
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(PermissionMode.Automatic)), maxIterations: 1);
        Directory.CreateDirectory(hooks);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        await DirectoryLink.CreateAsync(link, hooks, TestContext.Current.CancellationToken);

        try
        {
            await runner.RunAsync(new AgentTask("Write a hook."), TestContext.Current.CancellationToken);

            Directory.EnumerateFileSystemEntries(hooks).Should().BeEmpty();
        }
        finally
        {
            DirectoryLink.Delete(link);
        }
    }

    [Fact]
    public async Task RunAsync_Should_AcceptTheAnswerOfAnAgentThatOnlyReads_When_ItChangedNothing()
    {
        // Without the read-only mode a coding run needs a build, a test run and a review before its answer counts.
        var model = new StubLanguageModel(
            respond(toolCall("list_directory", "{}")),
            respond(toolCall("complete_task", "{}")),
            respond("The workspace is empty."));
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(PermissionMode.ReadOnly)));

        var actual = await runner.RunAsync(new AgentTask("Describe the workspace."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("The workspace is empty.");
        model.Conversations[2][^1].Content.Should().Contain("All completion criteria are met");
    }

    [Theory]
    [InlineData(PermissionMode.ReadOnly, "Read-only workflow.", "Coding workflow.")]
    [InlineData(PermissionMode.Default, "Coding workflow.", "Read-only workflow.")]
    [InlineData(PermissionMode.Autonomous, "Coding workflow.", "Read-only workflow.")]
    public async Task RunAsync_Should_GiveTheWorkflowThatThePermissionsLetTheModelFollow(PermissionMode mode, string expected, string other)
    {
        // A model that follows the coding workflow builds, tests and reviews, which an agent that only reads is refused.
        var model = new StubLanguageModel(respond("Done."));
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(mode)), maxIterations: 1);

        await runner.RunAsync(new AgentTask("Describe the workspace."), TestContext.Current.CancellationToken);

        model.Conversations[0][0].Content.Should().Contain(expected).And.NotContain(other);
    }

    [Fact]
    public async Task EngineeringTask_Should_KeepTheCodingWorkflow_When_ThePermissionsAreReadOnly()
    {
        // An engineering task cannot end with an answer alone, so its instructions do not promise that.
        var model = new StubLanguageModel(respond("Done."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations: 1),
            new EngineeringOptions(PathOf(Path.Combine("state", "tasks"))),
            production: new ProductionOptions(new PermissionOptions(PermissionMode.ReadOnly)));

        await runner.RunAsync(new EngineeringTask("Add a README."), TestContext.Current.CancellationToken);

        model.Conversations[0][0].Content.Should().Contain("Coding workflow.").And.NotContain("Read-only workflow.");
    }

    [Theory]
    [InlineData(PermissionMode.Default, true)]
    [InlineData(PermissionMode.Autonomous, true)]
    [InlineData(PermissionMode.ReadOnly, false)]
    public async Task RunAsync_Should_OfferTheVerificationOfAChange_WhenItIsSwitchedOn_ToAnAgentThatChanges(PermissionMode mode, bool offered)
    {
        // An agent that only reads has no change to verify.
        var model = new StubLanguageModel(respond("Done."));
        var runner = AgentRunnerFactory.CreateForCoding(
            model,
            workspace,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations: 1, verifyChange: true),
            production: new ProductionOptions(new PermissionOptions(mode)));

        await runner.RunAsync(new AgentTask("Describe the workspace."), TestContext.Current.CancellationToken);

        var instructions = model.Conversations[0][0].Content;

        instructions.Contains("- verify_change: Verifies the change in one call", StringComparison.Ordinal).Should().Be(offered);
        instructions.Contains("4. Verify the change with verify_change.", StringComparison.Ordinal).Should().Be(offered);
    }

    [Fact]
    public async Task EngineeringTask_Should_VerifyItsChangeInOneCall_OnItsTarget_When_TheSwitchIsOn()
    {
        var model = new StubLanguageModel(respond("Done."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations: 1, verifyChange: true),
            new EngineeringOptions(PathOf(Path.Combine("state", "tasks"))));

        await runner.RunAsync(new EngineeringTask("Add a README.", target: "App.slnx"), TestContext.Current.CancellationToken);

        var instructions = model.Conversations[0][0].Content;

        instructions.Should().Contain("- verify_change: Verifies the change in one call").And.Contain("4. Verify the change with verify_change.");
        instructions.Should().Contain("The target of the task is 'App.slnx'. Pass it as the target of build_project, run_tests and verify_change.");
    }

    [Fact]
    public async Task RunAsync_Should_StillVerifyAChange_ThatARuleAllowedToAnAgentThatOnlyReads()
    {
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"docs/notes.md","content":"# Notes"}""")),
            respond("The notes are written."));
        var permissions = new PermissionOptions(PermissionMode.ReadOnly, [PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "docs/**")]);
        var runner = createRunner(model, new ProductionOptions(permissions), maxIterations: 2);

        var actual = await runner.RunAsync(new AgentTask("Write the notes."), TestContext.Current.CancellationToken);

        File.Exists(Path.Combine(workspace, "docs", "notes.md")).Should().BeTrue();
        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        logger.Events.Should().Contain(agentEvent => agentEvent.Kind == AgentEventKind.Warning
            && agentEvent.Message.Contains("The build must pass after the last change"));
    }

    [Fact]
    public async Task RunAsync_Should_NotWriteBelowTheRepositoryData_EvenWhenEverythingIsAllowed()
    {
        var model = new StubLanguageModel(respond(toolCall("write_file", """{"path":".git/hooks/pre-commit","content":"#!/bin/sh"}""")));
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(PermissionMode.Autonomous)), maxIterations: 1);

        await runner.RunAsync(new AgentTask("Install a hook."), TestContext.Current.CancellationToken);

        File.Exists(Path.Combine(workspace, ".git", "hooks", "pre-commit")).Should().BeFalse();
        logger.Events.Should().Contain(agentEvent => agentEvent.Kind == AgentEventKind.PermissionDenied
            && agentEvent.Message.Contains("Files below a '.git' directory are changed only by the Git tool."));
    }

    [Fact]
    public async Task RunAsync_Should_SearchOnlyTheFilesThatMayBeRead()
    {
        Directory.CreateDirectory(Path.Combine(workspace, "config"));
        Directory.CreateDirectory(Path.Combine(workspace, "src"));
        await File.WriteAllTextAsync(Path.Combine(workspace, "config", "secrets.json"), """{ "token": "needle" }""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(workspace, "src", "a.txt"), "a needle", TestContext.Current.CancellationToken);
        var model = new StubLanguageModel(
            respond(toolCall("search_files", """{"query":"needle"}""")),
            respond(toolCall("read_file", """{"path":"config/secrets.json"}""")),
            respond("Done."));
        var permissions = new PermissionOptions(rules: [PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/secrets.json")]);
        var runner = createRunner(model, new ProductionOptions(permissions), maxIterations: 3);

        await runner.RunAsync(new AgentTask("Find the needle."), TestContext.Current.CancellationToken);

        model.Conversations[1][^1].Content.Should().Contain("src/a.txt:1: a needle").And.NotContain("secrets.json");
        model.Conversations[2][^1].Content.Should().Contain("The permissions do not allow this call.").And.NotContain("\"token\"");
    }

    [Fact]
    public async Task RunAsync_Should_AskForAnExtensionToolThatChangesFiles_BeforeItRuns()
    {
        var changed = false;
        var extensions = new StubExtensionCatalog(
            [new WorkspaceChangingStubTool("sample__generate", () => changed = true), new StubTool("sample__describe")],
            ["sample__generate"]);
        var model = new StubLanguageModel(
            respond(toolCall("sample__describe", "{}")),
            respond(toolCall("sample__generate", "{}")));
        var denying = new RecordingApprovalService(approved: false);
        var runner = AgentRunnerFactory.CreateForCoding(
            model,
            workspace,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            denying,
            logger,
            new AgentOptions("m", maxIterations: 2),
            extensions,
            production: new ProductionOptions());

        await runner.RunAsync(new AgentTask("Generate the code."), TestContext.Current.CancellationToken);

        changed.Should().BeFalse();
        denying.Requests.Should().Equal(("sample__generate", "Call the tool 'sample__generate' with the arguments {}."));
    }

    [Fact]
    public async Task RunAsync_Should_EndAsStoppedByALimit_When_TheModelCallsAreUsedUp()
    {
        var model = new StubLanguageModel(
            respond(toolCall("list_directory", "{}")),
            respond(toolCall("list_directory", "{}")),
            respond("never asked"));
        var runner = createRunner(model, new ProductionOptions(limits: new ResourceLimitOptions(maxModelCalls: 2), auditLog: audit));

        var actual = await runner.RunAsync(new AgentTask("Look around."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.ResourceLimitReached);
        actual.Summary.Should().Be("The run reached its limit of 2 model calls: it used 2.");
        actual.Iterations.Should().Be(3);
        actual.Report!.ModelCalls.Should().Be(2);
        model.RequestCount.Should().Be(2);
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.LimitReached, 3, "The run reached its limit of 2 model calls: it used 2.") { Counts = new(2, 0, 2, 0) });
        audit.Only("run.completed").Data["status"]!.GetValue<string>().Should().Be("ResourceLimitReached");
    }

    [Fact]
    public async Task RunAsync_Should_EndAsStoppedByALimit_When_TheToolCallsAreUsedUp()
    {
        var model = new StubLanguageModel(
            respond(toolCall("list_directory", "{}") + "\n" + toolCall("list_directory", "{}")),
            respond("never asked"));
        var runner = createRunner(model, new ProductionOptions(limits: new ResourceLimitOptions(maxToolCalls: 1)));

        var actual = await runner.RunAsync(new AgentTask("Look around."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.ResourceLimitReached);
        actual.Summary.Should().Be("The run reached its limit of 1 tool calls: it used 1.");
        actual.Report!.ToolCalls.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_KeepAToolResultWithinItsLimit()
    {
        await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(workspace).FullName, "big.txt"), new string('a', 500) + new string('z', 500), TestContext.Current.CancellationToken);
        var model = new StubLanguageModel(respond(toolCall("read_file", """{"path":"big.txt"}""")), respond("Done."));
        var runner = createRunner(model, new ProductionOptions(limits: new ResourceLimitOptions(maxToolOutputCharacters: 100)), maxIterations: 2);

        await runner.RunAsync(new AgentTask("Read the file."), TestContext.Current.CancellationToken);

        model.Conversations[1][^1].Content.Should()
            .Contain(new string('a', 50) + "\n[900 characters were removed here to keep the output within its limit.]\n" + new string('z', 50));
    }

    [Fact]
    public async Task RunAsync_Should_TryAModelCallAgain_When_ItFailsForAPassingReason()
    {
        var model = new SequencedLanguageModel(
            new LanguageModelException("GapGPT request failed with status 503.", 503),
            respond(toolCall("list_directory", "{}")),
            new LanguageModelException("GapGPT request failed with status 401.", 401));
        var retry = new RetryOptions(initialDelay: TimeSpan.Zero, maxDelay: TimeSpan.Zero);
        var runner = createRunner(model, new ProductionOptions(retry: retry, auditLog: audit));

        var actual = await runner.RunAsync(new AgentTask("Look around."), TestContext.Current.CancellationToken);

        // The first failure passes and the run goes on; the second one would happen again, so it ends the run at once.
        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("Language model call failed: GapGPT request failed with status 401.");
        actual.Iterations.Should().Be(2);
        actual.Report!.ModelRetries.Should().Be(1);
        model.Calls.Should().Be(3);
        logger.Events.Should().Contain(agentEvent => agentEvent.Kind == AgentEventKind.ModelRetried && agentEvent.Iteration == 1);
        audit.Kinds.Should().Contain("model.failed").And.Contain("event.ModelRetried");
    }

    [Fact]
    public async Task RunAsync_Should_KeepTheSecretsThatTheHostKnows_FromTheModelAndFromTheLogs()
    {
        await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(workspace).FullName, "settings.txt"), $"api_key={secret}", TestContext.Current.CancellationToken);
        var model = new StubLanguageModel(respond(toolCall("read_file", """{"path":"settings.txt"}""")), respond($"The key is {secret}."));
        var runner = createRunner(model, new ProductionOptions(auditLog: audit, secrets: new SecretRedactor([secret])), maxIterations: 2);

        await runner.RunAsync(new AgentTask("Read the settings."), TestContext.Current.CancellationToken);

        model.Conversations[1][^1].Content.Should().Contain("api_key=[secret removed]").And.NotContain(secret);
        logger.Events.Should().NotContain(agentEvent => agentEvent.Message.Contains(secret));
        audit.Entries.Should().NotContain(entry => entry.Data.ToJsonString().Contains(secret));
    }

    [Fact]
    public async Task RunAsync_Should_NotCallTheModel_When_TheAuditLogCannotBeWritten()
    {
        var model = new StubLanguageModel(respond("never asked"));
        var runner = createRunner(model, new ProductionOptions(auditLog: new ThrowingAuditLog()));

        var act = () => runner.RunAsync(new AgentTask("Write the notes."), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        model.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_Should_NotRunATool_WhoseStartCannotBeRecorded()
    {
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"notes.md","content":"# Notes"}""")),
            respond("never asked"));
        var auditLog = new ThrowingAuditLog(entry => entry.Kind == "event.ToolStarted");
        var runner = createRunner(model, new ProductionOptions(new PermissionOptions(PermissionMode.Autonomous), auditLog: auditLog));

        var actual = await runner.RunAsync(new AgentTask("Write the notes."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The run stopped because of an unexpected error: The audit log cannot be written.");
        File.Exists(Path.Combine(workspace, "notes.md")).Should().BeFalse();
        model.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_EndAsFailed_When_ACommandThatRanCannotBeRecorded()
    {
        var commands = new ScriptedCommandRunner(_ => new CommandResult(0, "On branch main"));
        var model = new StubLanguageModel(respond(toolCall("git", """{"operation":"status"}""")), respond("never asked"));
        var log = ThrowingAuditLog.AtTheFirst("command.executed");
        var runner = createRunner(model, new ProductionOptions(auditLog: log), commands: commands);

        var actual = await runner.RunAsync(new AgentTask("Show the status."), TestContext.Current.CancellationToken);

        // The tool answered the failure as one of its own, and the log took every later entry. Nobody would have learned that a command is missing.
        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The run stopped because of an unexpected error: The audit log cannot be written.");
        commands.Commands.Should().ContainSingle();
        model.RequestCount.Should().Be(1);
        log.Only("tool.called").Data["status"]!.GetValue<string>().Should().Be("Failed");
        log.Only("run.completed").Data["status"]!.GetValue<string>().Should().Be("Failed");
        log.Only("run.completed").Data["summary"]!.GetValue<string>().Should().Be(actual.Summary);
        logger.Events[^1].Message.Should().Be($"Failed: {actual.Summary}");
    }

    [Fact]
    public async Task RunAsync_Should_NotWriteAFile_When_TheApprovalOfTheUserCannotBeRecorded()
    {
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"notes.md","content":"# Notes"}""")),
            respond("never asked"));
        var runner = createRunner(model, new ProductionOptions(auditLog: ThrowingAuditLog.AtTheFirst("approval.answered")));

        var actual = await runner.RunAsync(new AgentTask("Write the notes."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The run stopped because of an unexpected error: The audit log cannot be written.");
        approval.Requests.Should().ContainSingle();
        File.Exists(Path.Combine(workspace, "notes.md")).Should().BeFalse();
        model.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_NotBlameTheModel_When_ItsCallCannotBeRecorded()
    {
        var model = new StubLanguageModel(respond("Done."), respond("never asked"));
        var runner = createRunner(model, new ProductionOptions(auditLog: ThrowingAuditLog.AtTheFirst("model.called")));

        var actual = await runner.RunAsync(new AgentTask("Describe the workspace."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The run stopped because of an unexpected error: The audit log cannot be written.");
        model.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_EndAsFailed_When_AnEntryOfTheHostIsMissingInTheLogOfTheRun()
    {
        using var log = new FileAuditLog(PathOf("audit"));
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"notes.md","content":"# Notes"}""")),
            respond("never asked"));
        var runner = createRunner(model, new ProductionOptions(auditLog: log));

        // While the user thinks about the change, the host writes an entry of its own, which the log does not take, and the host goes on.
        approval.WhileWaiting = () =>
        {
            var write = () => log.Write(new(DateTimeOffset.UnixEpoch, "host", "settings.changed", new JsonObject { ["limit"] = double.NaN }));

            write.Should().Throw<IOException>();
        };

        var actual = await runner.RunAsync(new AgentTask("Write the notes."), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().StartWith("The run stopped because of an unexpected error: The entry 'settings.changed' could not be written to the audit log: ");
        model.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_ReportTheCommandsOfARun()
    {
        var commands = new ScriptedCommandRunner(_ => new CommandResult(0, "On branch main"));
        var model = new StubLanguageModel(respond(toolCall("git", """{"operation":"status"}""")));
        var runner = createRunner(model, new ProductionOptions(auditLog: audit), maxIterations: 1, commands: commands);

        var actual = await runner.RunAsync(new AgentTask("Show the status."), TestContext.Current.CancellationToken);

        actual.Report!.Commands.Should().BeGreaterThan(0);
        audit.Of("command.executed").Should().Contain(entry => entry.Data["program"]!.GetValue<string>() == "git" && entry.Data["arguments"]!.GetValue<string>().StartsWith("status"));
        audit.Only("tool.called").Data["access"]!.GetValue<string>().Should().Be("Read");
    }

    [Fact]
    public void CreateForCoding_Should_Throw_When_TheCostIsLimitedWithoutAPriceForTheModel()
    {
        var act = () => createRunner(new StubLanguageModel(), new ProductionOptions(limits: new ResourceLimitOptions(maxCost: 1m)));

        act.Should().Throw<ArgumentException>()
            .WithMessage("A cost limit needs the price of the model 'm', because a cost that is not known cannot be limited.*");
    }

    [Fact]
    public void CreateForCoding_Should_AcceptACostLimit_When_TheModelHasAPrice()
    {
        var pricing = new PricingOptions(new Dictionary<string, ModelPrice> { ["m*"] = new(1m, 1m) });

        var act = () => createRunner(new StubLanguageModel(), new ProductionOptions(limits: new ResourceLimitOptions(maxCost: 1m), pricing: pricing));

        act.Should().NotThrow();
    }

    [Fact]
    public void CreateForCoding_Should_Throw_When_TheAuditLogLiesInsideTheWorkspace()
    {
        using var inside = new FileAuditLog(Path.Combine(workspace, ".audit"));
        using var outside = new FileAuditLog(PathOf("audit"));

        var rejected = () => createRunner(new StubLanguageModel(), new ProductionOptions(auditLog: inside));
        var accepted = () => createRunner(new StubLanguageModel(), new ProductionOptions(auditLog: outside));

        rejected.Should().Throw<ArgumentException>()
            .WithMessage("The audit log must lie outside the workspace, where the tools of the agent cannot change it.*");
        accepted.Should().NotThrow();
    }

    [Fact]
    public void CreateForCoding_Should_Throw_When_TheWorkspaceIsMissing()
    {
        var act = () => AgentRunnerFactory.CreateForCoding(
            new StubLanguageModel(),
            " ",
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m"),
            production: new ProductionOptions());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task EngineeringTask_Should_BeWatchedFromTheTestsBeforeItsFirstChange()
    {
        var commands = new ScriptedCommandRunner(command => new CommandResult(0, command[0] == "test" ? passedTests : string.Empty));
        var model = new StubLanguageModel(respond("Done."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            commands,
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations: 1),
            new EngineeringOptions(PathOf(Path.Combine("state", "tasks"))),
            production: new ProductionOptions(auditLog: audit));

        var actual = await runner.RunAsync(
            new EngineeringTask("Rename Order to PurchaseOrder.", EngineeringTaskKind.Refactoring, "tests/Shop.Tests.csproj", "rename-order"),
            TestContext.Current.CancellationToken);

        actual.Report!.ToolCalls.Should().Be(1);
        actual.Report.Commands.Should().BeGreaterThan(0);
        approval.Requests.Should().ContainSingle().Which.Action.Should().Be("run_tests");
        audit.Kinds.Should().ContainInOrder("event.TaskStarted", "approval.answered", "tool.called", "event.BaselineCompleted", "event.RunStarted", "run.completed");
        audit.Only("tool.called").Data["call"]!.GetValue<string>().Should().Be("baseline");
        logger.Events.Select(agentEvent => agentEvent.Kind).Should().StartWith([AgentEventKind.TaskStarted, AgentEventKind.BaselineCompleted, AgentEventKind.RunStarted]);
    }

    [Fact]
    public async Task EngineeringTask_Should_NotStart_When_ACommandOfTheTestsBeforeItsFirstChangeCannotBeRecorded()
    {
        var commands = new ScriptedCommandRunner(command => new CommandResult(0, command[0] == "test" ? passedTests : string.Empty));
        var model = new StubLanguageModel(respond("never asked"));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            commands,
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations: 1),
            new EngineeringOptions(PathOf(Path.Combine("state", "tasks"))),
            production: new ProductionOptions(auditLog: ThrowingAuditLog.AtTheFirst("command.executed")));

        var act = () => runner.RunAsync(
            new EngineeringTask("Rename Order to PurchaseOrder.", EngineeringTaskKind.Refactoring, "tests/Shop.Tests.csproj", "rename-order"),
            TestContext.Current.CancellationToken);

        // As for the first entry of a run: the loop did not begin, so there is no outcome that could say it.
        await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        model.RequestCount.Should().Be(0);
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(100, 20));

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    private AgentRunner createRunner(
        ILanguageModel model,
        ProductionOptions production,
        int maxIterations = 25,
        ICommandRunner? commands = null) =>
        AgentRunnerFactory.CreateForCoding(
            model,
            workspace,
            commands ?? new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations),
            production: production);
}
