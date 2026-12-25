using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Production;

/// <summary>
/// Runs the agent the way a host runs it for real: the host reads its configuration, starts the commands in the sandbox and the audit log
/// from it, and assembles the runner with the production options. The compiler, the test runner and Git are real.
/// Only the language model is scripted.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed partial class ProductionEndToEndTests : WorkspaceTestBase, IDisposable
{
    private const string testTarget = "tests/App.Tests.csproj";
    private const string targetArguments = """{"target":"tests/App.Tests.csproj"}""";
    private const string auditKeyVariable = "MTPR_E2E_AUDIT_KEY";
    private const string auditKey = "the key of the host for the audit log";
    private const string providerKey = "sk-live-0123456789abcdef";
    private const string reviewPassed = """{"complete":true,"issues":[]}""";

    // The agent has the key of the provider in its environment, as a host that calls a provider has.
    private readonly string providerKeyVariable = $"MTPR_E2E_PROVIDER_KEY_{Guid.NewGuid():N}";
    private readonly SpyAgentLogger logger = new();
    private readonly RecordingApprovalService approval = new();
    private readonly CommandAllowListPolicy policy = new(["git", "dotnet", "hostname"]);
    private readonly AgentTelemetry telemetry = new();
    private readonly MetricRecorder metrics;
    private readonly List<FileAuditLog> auditLogs = [];

    public ProductionEndToEndTests()
    {
        metrics = new(telemetry);
        Environment.SetEnvironmentVariable(providerKeyVariable, providerKey);
    }

    private string workspace => PathOf("workspace");

    private string auditDirectory => PathOf("audit");

    private string checkpoints => PathOf(Path.Combine("state", "tasks"));

    public new void Dispose()
    {
        Environment.SetEnvironmentVariable(providerKeyVariable, null);
        auditLogs.ForEach(log => log.Dispose());
        metrics.Dispose();
        telemetry.Dispose();

        var gitDirectory = Path.Combine(workspace, ".git");

        if (Directory.Exists(gitDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(gitDirectory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        base.Dispose();
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task CodingTask_RunsUnderTheConfigurationOfTheHost_AndLeavesARecordThatCanBeVerified()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(token);

        // The settings of the machine, and the settings of the user that replace single ones of them.
        var machine = await writeSettingsAsync("machine.json", $$"""
            {
              "model": "gpt-4o-mini",
              "maxIterations": 12,
              "permissions": {
                "mode": "acceptEdits",
                "rules": [
                  { "tool": "build_project", "decision": "allow" },
                  { "tool": "run_tests", "decision": "allow" },
                  { "tool": "evaluate_project", "decision": "allow" },
                  { "access": "write", "pattern": "deploy/**", "decision": "deny" }
                ]
              },
              "sandbox": { "variables": { "APP_STAGE": "agent" }, "commandTimeoutSeconds": 600 },
              "limits": { "maxCost": 0.01, "maxToolCalls": 40 },
              "retry": { "maxAttempts": 3, "initialDelaySeconds": 0.01, "maxDelaySeconds": 0.05 },
              "pricing": { "models": { "gpt-4o*": { "inputPerMillionTokens": 2.5, "outputPerMillionTokens": 10 } } },
              "audit": { "directory": {{JsonSerializer.Serialize(auditDirectory)}}, "keyVariable": "{{auditKeyVariable}}" }
            }
            """, token);
        var user = await writeSettingsAsync("user.json", """{ "model": "gpt-4o", "limits": { "maxCost": 1 } }""", token);
        var host = start([machine, user], ("MTPR_AGENT_MAXITERATIONS", "20"));

        host.Configuration.Agent.Model.Should().Be("gpt-4o");
        host.Configuration.Agent.MaxIterations.Should().Be(20);
        host.Configuration.Limits.MaxCost.Should().Be(1m);
        host.Configuration.Limits.MaxToolCalls.Should().Be(40);

        // The provider is overloaded once. The scripted author then reads a file with a secret, adds the feature with its test,
        // tries to write where a rule forbids it, runs a command, and verifies and reviews the change.
        // The ninth response is the answer of the reviewer.
        var model = new SequencedLanguageModel(
            new LanguageModelException("The provider is overloaded.", 503),
            respond(toolCall("read_file", """{"path":"local.settings.json"}""")),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "src/Greeter.cs", content = greeterWithFarewell }))),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/GreeterTests.cs", content = greeterTestsWithFarewell }))),
            respond(toolCall("write_file", """{"path":"deploy/release.yml","content":"steps: []"}""")),
            respond(toolCall("run_command", """{"command":"git status --short"}""")),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond(reviewPassed),
            respond(toolCall("complete_task", "{}")),
            respond("The greeter says goodbye now."));
        var runner = AgentRunnerFactory.CreateForCoding(
            model, workspace, host.Commands, policy, approval, logger, host.Configuration.Agent, production: host.Production);

        var actual = await runner.RunAsync(new AgentTask("Add a farewell to the greeter."), token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("The greeter says goodbye now.");

        // The permissions of the configuration decided every call but one: a command that no rule describes is left to the user.
        approval.Requests.Should().Equal(("run_command", "Run 'git status --short'."));
        contentOf(model, 6).Should().Contain("M src/Greeter.cs").And.Contain("M tests/GreeterTests.cs");
        File.Exists(Path.Combine(workspace, "deploy", "release.yml")).Should().BeFalse();
        contentOf(model, 5).Should().Contain("The permissions do not allow this call. The rule 'deny write access on 'deploy/**'' describes the call.");

        // The model never saw the key of the provider, although a file of the workspace holds it.
        contentOf(model, 2).Should().Contain("\"apiKey\": \"[secret removed]\"").And.NotContain(providerKey);

        // The tests of the project ran in the sandbox: they saw the variable of the host, and not the key of the provider.
        contentOf(model, 8).Should().Contain("Passed!").And.Contain("Total:     3");
        contentOf(model, 11).Should().Contain("All completion criteria are met");

        // The outcome carries what the run used. The failed call was tried again, and the reviewer is a model call as well.
        var report = actual.Report!;

        model.Calls.Should().Be(12);
        report.ModelCalls.Should().Be(11);
        report.ModelRetries.Should().Be(1);
        report.PromptTokens.Should().Be(11_000);
        report.CompletionTokens.Should().Be(2_200);
        report.Cost.Should().Be(0.0495m);
        report.Currency.Should().Be("USD");
        report.TokensAreEstimated.Should().BeFalse();
        report.Models.Should().ContainSingle().Which.Model.Should().Be("gpt-4o");
        report.ToolCalls.Should().Be(9);
        report.Tools.Select(tool => (tool.Tool, tool.Calls, tool.Failures)).Should().Equal(
            ("read_file", 1, 0), ("write_file", 3, 1), ("run_command", 1, 0), ("build_project", 1, 0), ("run_tests", 1, 0), ("review_code", 1, 0), ("complete_task", 1, 0));
        report.Commands.Should().BeGreaterThan(2);
        report.CommandDuration.Should().BeGreaterThan(TimeSpan.Zero).And.BeLessThanOrEqualTo(report.Duration);
        logger.Events.TakeLast(2).Select(agentEvent => agentEvent.Kind).Should().Equal(AgentEventKind.UsageReported, AgentEventKind.RunCompleted);
        logger.Events[^2].Message.Should().StartWith("11 model call(s), 11000 + 2200 tokens, 0.0495 USD; 9 tool call(s), ");

        // Whoever watched the run saw the same numbers: every event carried the counts of its moment, with the call of the reviewer in them.
        logger.Events[0].Counts.Should().Be(new RunCounts(ModelCalls: 0, ModelRetries: 0, ToolCalls: 0, DeniedCalls: 0));
        logger.Events[^1].Counts.Should().Be(new RunCounts(ModelCalls: 11, ModelRetries: 1, ToolCalls: 9, DeniedCalls: 1));
        logger.Events.Should().Contain(agentEvent => agentEvent.Kind == AgentEventKind.ModelRetried && agentEvent.Iteration == 1);
        logger.Events.Should().Contain(agentEvent => agentEvent.Kind == AgentEventKind.PermissionDenied && agentEvent.Iteration == 4);
        logger.Events.Should().NotContain(agentEvent => agentEvent.Message.Contains(providerKey));

        // The audit log is complete up to the entry that the host saw last, and only the key of the host verifies it.
        var verification = await AuditLogVerifier.VerifyAsync(host.AuditLog.FilePath, host.Configuration.GetAuditKey(), token);
        var auditText = await readSharedAsync(host.AuditLog.FilePath, token);
        var entries = entriesOf(auditText);

        verification.IsValid.Should().BeTrue(verification.Problem);
        verification.Entries.Should().Be(entries.Count);
        verification.LastHash.Should().Be(host.AuditLog.LastHash).And.HaveLength(64);
        (await AuditLogVerifier.VerifyAsync(host.AuditLog.FilePath, key: null, token)).IsValid.Should().BeFalse();
        Path.GetDirectoryName(host.AuditLog.FilePath).Should().Be(auditDirectory);

        // It says who decided what, which commands ran, and what the run used, and it does not hold the secret.
        entries.Select(entry => entry.GetProperty("run").GetString()).Distinct().Should().ContainSingle();
        kindsOf(entries).Should().ContainInOrder("event.RunStarted", "event.ModelRetried", "model.called", "tool.called", "command.executed", "run.completed", "event.UsageReported", "event.RunCompleted");
        dataOf(entries, "tool.called").Select(data => (data.GetProperty("tool").GetString(), data.GetProperty("decision").GetString(), data.GetProperty("status").GetString())).Should().Equal(
            ("read_file", "Allow", "Succeeded"),
            ("write_file", "Allow", "Succeeded"),
            ("write_file", "Allow", "Succeeded"),
            ("write_file", "Deny", "Denied"),
            ("run_command", "Ask", "Succeeded"),
            ("build_project", "Allow", "Succeeded"),
            ("run_tests", "Allow", "Succeeded"),
            ("review_code", "Allow", "Succeeded"),
            ("complete_task", "Allow", "Succeeded"));
        dataOf(entries, "approval.answered").Should().OnlyContain(data => data.GetProperty("approved").GetBoolean())
            .And.ContainSingle(data => data.GetProperty("decidedBy").GetString() == "user")
            .Which.GetProperty("action").GetString().Should().Be("run_command");
        dataOf(entries, "command.executed").Should().Contain(data => data.GetProperty("program").GetString() == "dotnet"
            && data.GetProperty("arguments").GetString()!.StartsWith("test ")
            && data.GetProperty("exitCode").GetInt32() == 0);
        dataOf(entries, "run.completed").Should().ContainSingle().Which.GetProperty("cost").GetDecimal().Should().Be(0.0495m);
        auditText.Should().NotContain(providerKey);

        // An entry that is changed afterwards is found.
        var changed = PathOf("changed.jsonl");

        await File.WriteAllTextAsync(changed, auditText.Replace("\"status\":\"Denied\"", "\"status\":\"Succeeded\""), token);

        var tampered = await AuditLogVerifier.VerifyAsync(changed, host.Configuration.GetAuditKey(), token);

        tampered.IsValid.Should().BeFalse();
        tampered.InvalidLine.Should().Be(tampered.Entries + 1);
        tampered.Problem.Should().StartWith("The entry does not carry the hash of its content");

        // The measurements of the run are published under the meter of the agent.
        metrics.Of("mtpr.agent.runs").Should().ContainSingle().Which.Tags["status"].Should().Be("Succeeded");
        metrics.Of("mtpr.agent.model.retries").Should().ContainSingle();
        metrics.Of("mtpr.agent.model.calls").Count(call => call.Tags["outcome"] == "answered").Should().Be(11);
        metrics.Of("mtpr.agent.model.tokens").Sum(measurement => measurement.Value).Should().Be(13_200);
        metrics.Of("mtpr.agent.model.cost").Sum(measurement => measurement.Value).Should().BeApproximately(0.0495, 1e-9);
        metrics.Of("mtpr.agent.tool.calls").Should().HaveCount(9);
        metrics.Of("mtpr.agent.commands").Should().Contain(command => command.Tags["program"] == "dotnet" && command.Tags["outcome"] == "succeeded");
        metrics.Of("mtpr.agent.permission.decisions").Should().ContainSingle(decision => decision.Tags["decision"] == "Deny" && decision.Tags["access"] == "Write");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task CodingTask_VerifiesItsChangeInOneCall_AndAChangeAfterTheVerificationNeedsAnotherOne()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(token);

        var settings = await writeSettingsAsync("agent.json", $$"""
            {
              "model": "gpt-4o",
              "verifyChange": true,
              "permissions": {
                "mode": "acceptEdits",
                "rules": [
                  { "tool": "build_project", "decision": "allow" },
                  { "tool": "run_tests", "decision": "allow" }
                ]
              },
              "sandbox": { "variables": { "APP_STAGE": "agent" }, "commandTimeoutSeconds": 600 },
              "limits": { "maxToolCalls": 40 },
              "audit": { "directory": {{JsonSerializer.Serialize(auditDirectory)}}, "keyVariable": "{{auditKeyVariable}}" }
            }
            """, token);
        var host = start([settings]);
        var greeterWithComment = greeterWithFarewell.Replace("public static class Greeter", "// Says hello and goodbye.\npublic static class Greeter", StringComparison.Ordinal);

        // The author changes the greeter, verifies the change in one call, and changes it once more after the verification.
        // The fourth and the eighth responses are the answers of the reviewer, which the review step of a verification calls.
        var model = new SequencedLanguageModel(
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "src/Greeter.cs", content = greeterWithFarewell }))),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/GreeterTests.cs", content = greeterTestsWithFarewell }))),
            respond(toolCall("verify_change", targetArguments)),
            respond(reviewPassed),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "src/Greeter.cs", content = greeterWithComment }))),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("verify_change", targetArguments)),
            respond(reviewPassed),
            respond(toolCall("complete_task", "{}")),
            respond("The greeter says goodbye now."));
        var runner = AgentRunnerFactory.CreateForCoding(
            model, workspace, host.Commands, policy, approval, logger, host.Configuration.Agent, production: host.Production);

        var actual = await runner.RunAsync(new AgentTask("Add a farewell to the greeter."), token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        greeterWithComment.Should().NotBe(greeterWithFarewell);
        model.Requests[0].Messages[0].Content.Should().Contain("4. Verify the change with verify_change.");
        contentOf(model, 4).Should().Contain("Verified: 'tests/App.Tests.csproj' was built, its ").And.Contain("review_code (call-3-1.3): Succeeded");

        // The verification is not the completion: a change after it discarded what it proved, and the task needed another one.
        contentOf(model, 6).Should().Contain("The build must pass after the last change");
        contentOf(model, 9).Should().Contain("All completion criteria are met");

        // Every step ran as a call of its own, under the permissions, and the limit counted the steps and not the composite calls.
        var report = actual.Report!;

        report.ToolCalls.Should().Be(11);
        report.Tools.Select(tool => (tool.Tool, tool.Calls)).Should().Equal(
            ("write_file", 3), ("build_project", 2), ("run_tests", 2), ("review_code", 2), ("complete_task", 2));
        logger.Events.Where(agentEvent => agentEvent.Iteration == 3 && agentEvent.Kind == AgentEventKind.ToolCompleted).Select(agentEvent => (agentEvent.Message, agentEvent.Counts!.ToolCalls)).Should().Equal(
            ("build_project (call-3-1.1): Succeeded", 3), ("run_tests (call-3-1.2): Succeeded", 4), ("review_code (call-3-1.3): Succeeded", 5), ("verify_change (call-3-1): Succeeded", 5));
        logger.Events[^1].Counts!.ToolCalls.Should().Be(report.ToolCalls);

        var entries = entriesOf(await readSharedAsync(host.AuditLog.FilePath, token));

        (await AuditLogVerifier.VerifyAsync(host.AuditLog.FilePath, host.Configuration.GetAuditKey(), token)).IsValid.Should().BeTrue();
        dataOf(entries, "tool.called")
            .Where(data => data.GetProperty("call").GetString()!.StartsWith("call-3-1", StringComparison.Ordinal))
            .Select(data => (data.GetProperty("call").GetString(), data.TryGetProperty("parent", out var parent) ? parent.GetString() : null, data.TryGetProperty("composite", out _)))
            .Should().Equal(("call-3-1.1", "call-3-1", false), ("call-3-1.2", "call-3-1", false), ("call-3-1.3", "call-3-1", false), ("call-3-1", null, true));
    }

    [Fact]
    public async Task ReadOnlyAgent_LooksAtTheRepository_AndChangesNothing()
    {
        var token = TestContext.Current.CancellationToken;
        await createWorkspaceAsync(token);

        // The log is written without a key here: its entries still follow each other, which is verified without a key.
        var settings = await writeSettingsAsync("agent.json", $$"""
            {
              "model": "gpt-4o",
              "permissions": { "mode": "readOnly" },
              "audit": { "directory": {{JsonSerializer.Serialize(auditDirectory)}} }
            }
            """, token);
        var host = start([settings]);
        var model = new SequencedLanguageModel(
            respond(toolCall("git", """{"operation":"log"}""")),
            respond(toolCall("write_file", """{"path":"src/Greeter.cs","content":"// gone"}""")),
            respond(toolCall("git", """{"operation":"add","paths":["src/Greeter.cs"]}""")),
            respond(toolCall("search_files", """{"query":"Greet("}""")),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_command", """{"command":"git stash"}""")),
            respond(toolCall("complete_task", "{}")),
            respond("The greeter greets by name. Nothing was changed."));
        var runner = AgentRunnerFactory.CreateForCoding(
            model, workspace, host.Commands, policy, approval, logger, host.Configuration.Agent, production: host.Production);

        var actual = await runner.RunAsync(new AgentTask("Explain what the greeter does."), token);

        // An agent that only reads has nothing to build, test or review, so its answer completes the run.
        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("The greeter greets by name. Nothing was changed.");
        contentOf(model, 7).Should().Contain("All completion criteria are met");

        // Reading works with the real Git and the real files.
        contentOf(model, 1).Should().Contain("status=\"Succeeded\"").And.Contain("baseline");
        contentOf(model, 4).Should().Contain("src/Greeter.cs:11:").And.Contain("tests/GreeterTests.cs:6:");

        // Whatever changes files, the index of Git or anything else by running a program is refused, and the user is not asked.
        contentOf(model, 2).Should().Contain("The permissions do not allow this call. The permission mode 'ReadOnly' decides calls with write access that no rule describes.");
        contentOf(model, 3).Should().Contain("The permission mode 'ReadOnly' decides calls with write access that no rule describes.");
        contentOf(model, 5).Should().Contain("The permission mode 'ReadOnly' decides calls with execute access that no rule describes.");
        contentOf(model, 6).Should().Contain("The permission mode 'ReadOnly' decides calls with execute access that no rule describes.");
        approval.Requests.Should().BeEmpty();
        logger.Events.Count(agentEvent => agentEvent.Kind == AgentEventKind.PermissionDenied).Should().Be(4);
        (await File.ReadAllTextAsync(Path.Combine(workspace, "src", "Greeter.cs"), token)).Should().Be(greeter);
        (await new ProcessCommandRunner().RunAsync("git", ["status", "--porcelain"], workspace, token)).Output.Should().BeEmpty();

        var report = actual.Report!;

        report.ToolCalls.Should().Be(7);
        report.Tools.Select(tool => (tool.Tool, tool.Calls, tool.Failures)).Should().Equal(
            ("git", 2, 1), ("write_file", 1, 1), ("search_files", 1, 0), ("build_project", 1, 1), ("run_command", 1, 1), ("complete_task", 1, 0));
        report.Commands.Should().Be(1);
        report.Cost.Should().BeNull();

        var verification = await AuditLogVerifier.VerifyAsync(host.AuditLog.FilePath, key: null, token);
        var entries = entriesOf(await readSharedAsync(host.AuditLog.FilePath, token));

        verification.IsValid.Should().BeTrue(verification.Problem);
        verification.LastHash.Should().Be(host.AuditLog.LastHash);
        dataOf(entries, "tool.called").Select(data => (data.GetProperty("access").GetString(), data.GetProperty("decision").GetString())).Should().Equal(
            ("Read", "Allow"), ("Write", "Deny"), ("Write", "Deny"), ("Read", "Allow"), ("Execute", "Deny"), ("Execute", "Deny"), ("State", "Allow"));
        dataOf(entries, "command.executed").Should().ContainSingle().Which.GetProperty("arguments").GetString().Should().StartWith("log");
        metrics.Of("mtpr.agent.permission.decisions").Count(decision => decision.Tags["decision"] == "Deny").Should().Be(4);
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task EngineeringTask_StopsAtItsBudget_AndIsContinuedByAHostThatRaisesIt()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(token, greeterWithFarewell);

        const string limitReached = "The run reached its limit of 0.015 USD: it used 0.018.";
        const string notes = "The farewell had no test. FarewellTests covers it; the tests still have to run.";
        var settings = await writeSettingsAsync("agent.json", $$"""
            {
              "model": "gpt-4o",
              "permissions": {
                "mode": "acceptEdits",
                "rules": [
                  { "tool": "build_project", "decision": "allow" },
                  { "tool": "run_tests", "decision": "allow" },
                  { "tool": "evaluate_project", "decision": "allow" }
                ]
              },
              "sandbox": { "variables": { "APP_STAGE": "agent" } },
              "limits": { "maxCost": 0.015 },
              "pricing": { "models": { "gpt-4o": { "inputPerMillionTokens": 2.5, "outputPerMillionTokens": 10 } } },
              "audit": { "directory": {{JsonSerializer.Serialize(auditDirectory)}}, "keyVariable": "{{auditKeyVariable}}" }
            }
            """, token);
        var options = new EngineeringOptions(checkpoints);
        var store = new FileTaskCheckpointStore(checkpoints);

        // The first run finds what is not tested and writes the test. Its fifth model call would exceed what the run may cost.
        var firstHost = start([settings]);
        var firstModel = new SequencedLanguageModel(
            respond(toolCall("find_untested_code", "{}")),
            respond(toolCall("read_file", """{"path":"src/Greeter.cs"}""")),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/FarewellTests.cs", content = farewellTests }))),
            respond(toolCall("record_progress", JsonSerializer.Serialize(new { notes }))),
            respond("never asked"));
        var firstRunner = AgentRunnerFactory.CreateForEngineering(
            firstModel, workspace, firstHost.Commands, policy, approval, logger, firstHost.Configuration.Agent, options, production: firstHost.Production);

        var stopped = await firstRunner.RunAsync(
            new EngineeringTask("Add tests for the farewell of the greeter.", EngineeringTaskKind.TestGeneration, testTarget, "farewell-tests"),
            token);

        stopped.Status.Should().Be(AgentStatus.ResourceLimitReached, stopped.Summary);
        stopped.Summary.Should().Be(limitReached);
        firstModel.Calls.Should().Be(4);
        stopped.Report!.ModelCalls.Should().Be(4);
        stopped.Report.Cost.Should().Be(0.018m);

        // The tests from before the first change ran in the sandbox and count as a tool call of the run.
        stopped.Report.ToolCalls.Should().Be(5);
        stopped.Report.Tools[0].Tool.Should().Be("run_tests");
        logger.Events.Select(agentEvent => agentEvent.Kind).Should()
            .StartWith([AgentEventKind.TaskStarted, AgentEventKind.BaselineCompleted, AgentEventKind.RunStarted])
            .And.Contain(AgentEventKind.LimitReached);
        logger.Events[1].Message.Should().Be("2 test(s) passed before the first change.");
        contentOf(firstModel, 1).Should().Contain("src/Greeter.cs:");

        // What the run found out and changed is in its checkpoint, with the reason why it stopped.
        var interrupted = await store.FindAsync("farewell-tests", token);

        interrupted!.Status.Should().Be(AgentStatus.ResourceLimitReached);
        interrupted.Summary.Should().Be(limitReached);
        interrupted.ProgressNotes.Should().Be(notes);
        interrupted.ChangedPaths.Should().Equal("tests/FarewellTests.cs");
        interrupted.TestRuns.Should().ContainSingle().Which.TestCount.Should().Be(2);

        // The host raises the limit with an environment variable and continues the task with a new runner, which starts from zero.
        var secondHost = start([settings], ("MTPR_AGENT_LIMITS__MAXCOST", "1"));
        var secondModel = new SequencedLanguageModel(
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond(reviewPassed),
            respond(toolCall("complete_task", "{}")),
            respond("The farewell is tested."));
        var secondRunner = AgentRunnerFactory.CreateForEngineering(
            secondModel, workspace, secondHost.Commands, policy, approval, logger, secondHost.Configuration.Agent, options, production: secondHost.Production);

        var actual = await secondRunner.ResumeAsync("farewell-tests", token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("The farewell is tested.");
        actual.Report!.ModelCalls.Should().Be(6);
        actual.Report.Cost.Should().Be(0.027m);
        secondModel.Requests[0].Messages[0].Content.ReplaceLineEndings("\n").Should()
            .Contain($"The task is continued. An earlier run worked on it. It ended with ResourceLimitReached: {limitReached}")
            .And.Contain($"Progress notes:\n{notes}\n");
        contentOf(secondModel, 2).Should().Contain("Passed!").And.Contain("Total:     3");
        contentOf(secondModel, 5).Should().Contain("All completion criteria are met");
        approval.Requests.Should().BeEmpty();

        var finished = await store.FindAsync("farewell-tests", token);

        finished!.Status.Should().Be(AgentStatus.Succeeded);
        finished.Runs.Should().Be(2);
        finished.TestRuns.Select(run => (run.Succeeded, run.TestCount)).Should().Equal((true, 2), (true, 3));

        // Every start of the host wrote a log of its own, and each of them is complete.
        Directory.GetFiles(auditDirectory, "audit-*.jsonl").Should().HaveCount(2);

        foreach (var (log, status, cost) in new[] { (firstHost.AuditLog, "ResourceLimitReached", 0.018m), (secondHost.AuditLog, "Succeeded", 0.027m) })
        {
            var verification = await AuditLogVerifier.VerifyAsync(log.FilePath, secondHost.Configuration.GetAuditKey(), token);
            var completed = dataOf(entriesOf(await readSharedAsync(log.FilePath, token)), "run.completed").Should().ContainSingle().Subject;

            verification.IsValid.Should().BeTrue(verification.Problem);
            verification.LastHash.Should().Be(log.LastHash);
            completed.GetProperty("status").GetString().Should().Be(status);
            completed.GetProperty("cost").GetDecimal().Should().Be(cost);
        }

        metrics.Of("mtpr.agent.runs").Select(run => run.Tags["status"]).Should().Equal("ResourceLimitReached", "Succeeded");
    }

    [Fact]
    public async Task Agent_StaysInsideTheWorkspace_EvenWhenItsPermissionsAllowEverything()
    {
        var token = TestContext.Current.CancellationToken;
        await createWorkspaceAsync(token);

        // A directory of the workspace is a link to a directory of another project.
        var outside = Directory.CreateDirectory(PathOf("outside")).FullName;
        var link = Path.Combine(workspace, "shared");
        await File.WriteAllTextAsync(Path.Combine(outside, "secret.txt"), "needle: what another project keeps to itself", token);
        await writeAsync("docs/notes.md", "needle: what this project wrote down", token);
        await DirectoryLink.CreateAsync(link, outside, token);

        try
        {
            var settings = await writeSettingsAsync("agent.json", $$"""
                {
                  "model": "gpt-4o",
                  "maxIterations": 7,
                  "permissions": { "mode": "autonomous" },
                  "audit": { "directory": {{JsonSerializer.Serialize(auditDirectory)}} }
                }
                """, token);
            var host = start([settings]);
            var model = new SequencedLanguageModel(
                respond(toolCall("read_file", """{"path":"shared/secret.txt"}""")),
                respond(toolCall("read_file", """{"path":"../outside/secret.txt"}""")),
                respond(toolCall("search_files", """{"query":"needle"}""")),
                respond(toolCall("list_directory", """{"path":"shared"}""")),
                respond(toolCall("write_file", """{"path":"shared/planted.txt","content":"planted"}""")),
                respond(toolCall("read_file", """{"path":"docs/notes.md"}""")),
                respond(toolCall("run_command", """{"command":"hostname"}""")));
            var runner = AgentRunnerFactory.CreateForCoding(
                model, workspace, host.Commands, policy, approval, logger, host.Configuration.Agent, production: host.Production);

            var actual = await runner.RunAsync(new AgentTask("Find every needle."), token);

            actual.Status.Should().Be(AgentStatus.IterationLimitReached, actual.Summary);

            // Neither the link nor a path that climbs out of the workspace leads to the other project.
            contentOf(model, 1).Should().Contain("Path 'shared/secret.txt' leads outside the workspace through a link.");
            contentOf(model, 2).Should().Contain("Path '../outside/secret.txt' is outside the workspace.");
            contentOf(model, 3).Should().Contain("docs/notes.md:1: needle: what this project wrote down").And.NotContain("secret.txt");
            contentOf(model, 4).Should().Contain("Path 'shared' leads outside the workspace through a link.");
            contentOf(model, 5).Should().Contain("Path 'shared/planted.txt' leads outside the workspace through a link.");
            contentOf(model, 6).Should().Contain("needle: what this project wrote down");
            model.Requests.SelectMany(request => request.Messages).Should().NotContain(message => message.Content.Contains("another project keeps"));
            Directory.GetFileSystemEntries(outside).Select(Path.GetFileName).Should().Equal("secret.txt");

            // The command policy of the host allows the program, and the sandbox of the commands does not start it.
            var entries = entriesOf(await readSharedAsync(host.AuditLog.FilePath, token));

            // Five of the seven calls were denied, each of them by a policy and none by the permissions, and whoever watched the run saw that count.
            logger.Events.Should().ContainSingle(agentEvent => agentEvent.Kind == AgentEventKind.ToolCompleted && agentEvent.Message == "run_command (call-7-1): Denied")
                .Which.Counts.Should().Be(new RunCounts(ModelCalls: 7, ModelRetries: 0, ToolCalls: 7, DeniedCalls: 5));
            logger.Events.Should().NotContain(agentEvent => agentEvent.Kind == AgentEventKind.PermissionDenied);
            dataOf(entries, "command.executed").Should().Contain(data => data.GetProperty("program").GetString() == "hostname"
                && data.GetProperty("exitCode").ValueKind == JsonValueKind.Null);

            // The permissions allowed every one of these calls: what stopped them holds without any permission rule.
            approval.Requests.Should().BeEmpty();
            dataOf(entries, "tool.called")
                .Select(data => (data.GetProperty("tool").GetString(), data.GetProperty("decision").GetString(), data.GetProperty("status").GetString())).Should().Equal(
                    ("read_file", "Allow", "Denied"),
                    ("read_file", "Allow", "Denied"),
                    ("search_files", "Allow", "Succeeded"),
                    ("list_directory", "Allow", "Denied"),
                    ("write_file", "Allow", "Denied"),
                    ("read_file", "Allow", "Succeeded"),
                    ("run_command", "Allow", "Denied"));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1_000, 200));

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    /// <returns>What the model was sent last with its call of the given number, starting with 0: the result of the step before it.</returns>
    private static string contentOf(SequencedLanguageModel model, int call) => model.Requests[call].Messages[^1].Content;

    private static IEnumerable<string?> kindsOf(IReadOnlyList<JsonElement> entries) =>
        entries.Select(entry => entry.GetProperty("kind").GetString());

    private static List<JsonElement> dataOf(IReadOnlyList<JsonElement> entries, string kind) =>
        [.. entries.Where(entry => entry.GetProperty("kind").GetString() == kind).Select(entry => entry.GetProperty("data"))];

    private static IReadOnlyList<JsonElement> entriesOf(string auditText) =>
        [.. auditText.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonElement.Parse(line))];

    // The log is still open for writing, so it is read without claiming it.
    private static async Task<string> readSharedAsync(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        return await reader.ReadToEndAsync(token);
    }

    /// <summary>
    /// Does what a host does when it starts: it reads the configuration, and creates the command runner, the audit log
    /// and the production options from it.
    /// </summary>
    private Host start(IReadOnlyList<string> files, params (string Name, string Value)[] variables)
    {
        Dictionary<string, string> environment = new() { [auditKeyVariable] = auditKey, [providerKeyVariable] = providerKey };

        foreach (var (name, value) in variables)
        {
            environment[name] = value;
        }

        var configuration = AgentConfigurationLoader.Load(files, environment);
        var auditLog = new FileAuditLog(configuration.AuditDirectory!, key: configuration.GetAuditKey());

        auditLogs.Add(auditLog);

        return new(
            configuration,
            new ProcessCommandRunner(configuration.CreateSandboxOptions(workspace)),
            auditLog,
            configuration.CreateProductionOptions(workspace, auditLog, telemetry));
    }

    // The settings lie outside the workspace, where the agent cannot change what it may do.
    private async Task<string> writeSettingsAsync(string name, string json, CancellationToken token)
    {
        var path = Path.Combine(PathOf("settings"), name);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, json, token);

        return path;
    }

    private async Task createWorkspaceAsync(CancellationToken token, string greeterSource = greeter)
    {
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");

        if (string.IsNullOrWhiteSpace(packages))
        {
            packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var config = new XDocument(new XElement("configuration", new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "cache"), new XAttribute("value", packages))),
            new XElement("auditSources", new XElement("clear"))));

        await writeAsync("NuGet.Config", config.ToString(), token);
        await writeAsync(".gitignore", "bin/\nobj/\nTestResults/\nlocal.settings.json\n", token);
        await writeAsync("local.settings.json", $$"""{ "provider": { "apiKey": "{{providerKey}}" } }""", token);
        await writeAsync("src/App.csproj", libraryProject, token);
        await writeAsync("src/Greeter.cs", greeterSource, token);
        await writeAsync("tests/App.Tests.csproj", testProject, token);
        await writeAsync("tests/GreeterTests.cs", greeterTests, token);
        await writeAsync("tests/EnvironmentTests.cs", environmentTestsTemplate.Replace("{ProviderKeyVariable}", providerKeyVariable, StringComparison.Ordinal), token);

        // The host prepares the repository itself, outside of the sandbox of the agent.
        var commands = new ProcessCommandRunner();

        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, workspace, token);

            result.ExitCode.Should().Be(0, result.Output);
        }
    }

    private async Task writeAsync(string relativePath, string content, CancellationToken token)
    {
        var path = Path.Combine(workspace, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, token);
    }

    private sealed record Host(AgentConfiguration Configuration, ProcessCommandRunner Commands, FileAuditLog AuditLog, ProductionOptions Production);
}
