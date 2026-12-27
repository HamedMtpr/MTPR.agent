using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Workflows;

namespace MTPR.Agent.Core.Tests.Workflows;

/// <summary>
/// The workflow <c>dotnet.verify-module</c>: it maps the name of a module to its one test project, and builds and tests that project with the tools
/// of the agent, through the executor of every tool call, without a model.
/// </summary>
public sealed class VerifyModuleWorkflowTests : WorkspaceTestBase
{
    private const string passed = "Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3";
    private const string testProject = """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>""";
    private const string library = """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""";

    private readonly SpyAgentLogger logger = new();
    private readonly RecordingAuditLog audit = new();

    public VerifyModuleWorkflowTests()
    {
        // A library that has the name of a module is not its test project; a test project that has it is.
        write("src/Billing/Billing.csproj", library);
        write("tests/Billing.Tests/Billing.Tests.csproj", testProject);
        write("tests/Stock/Stock.csproj", testProject);
        write("tests/Orders/Orders.csproj", testProject);
        write("tests/Orders.Tests/Orders.Tests.csproj", testProject);
    }

    [Fact]
    public async Task RunAsync_Should_BuildAndTestTheOneTestProjectOfTheModule_WithoutAModel()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? passed : "Build succeeded."));

        var actual = await create(commands).RunAsync(WorkflowNames.VerifyModule, "billing", TestContext.Current.CancellationToken);

        // Its success means that the build and the tests passed, and nothing more.
        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be(
            "The module 'billing' passed: 'tests/Billing.Tests/Billing.Tests.csproj' was built and its 3 test(s) passed. This verifies no change, completes no task and allows no merge.");
        actual.Iterations.Should().Be(0);
        actual.Report.Should().BeNull("a workflow without production options measures nothing");
        commands.Commands.Should().HaveCount(2);
        commands.Commands[0].Should().StartWith("dotnet build --nologo ").And.EndWith(Path.Combine("tests", "Billing.Tests", "Billing.Tests.csproj"));
        commands.Commands[1].Should().StartWith("dotnet test --nologo ").And.Contain("Billing.Tests.csproj").And.NotContain("--filter");
        logger.Events.Select(e => (e.Kind, e.Message)).Should().Equal(
            (AgentEventKind.RunStarted, "dotnet.verify-module: billing"),
            (AgentEventKind.ToolStarted, "build_project (step-1)"),
            (AgentEventKind.ToolCompleted, "build_project (step-1): Succeeded"),
            (AgentEventKind.ToolStarted, "run_tests (step-2)"),
            (AgentEventKind.ToolCompleted, "run_tests (step-2): Succeeded"),
            (AgentEventKind.RunCompleted, $"Succeeded: {actual.Summary}"));
    }

    [Fact]
    public async Task RunAsync_Should_DescribeItsSteps_AsARunOfTheAgentDescribesItsCalls()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? passed : "Build succeeded."));

        await create(commands).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        var calls = logger.Events.Where(e => e.Kind is AgentEventKind.ToolStarted or AgentEventKind.ToolCompleted).Select(e => e.Call!).ToList();

        calls.Select(call => (call.Id, call.Tool, call.Status)).Should().Equal(
            ("step-1", "build_project", null),
            ("step-1", "build_project", ToolStatus.Succeeded),
            ("step-2", "run_tests", null),
            ("step-2", "run_tests", ToolStatus.Succeeded));
        calls.Should().OnlyContain(call => call.Arguments.GetProperty("target").GetString() == "tests/Billing.Tests/Billing.Tests.csproj");
        calls[1].Result.Should().Contain("Build succeeded.");
        calls[3].Tests.Should().BeEquivalentTo(new TestSummary(3, 0, 0, []));
    }

    [Fact]
    public async Task RunAsync_Should_FindATestProjectThatHasTheNameOfTheModule()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? passed : string.Empty));

        var actual = await create(commands).RunAsync(WorkflowNames.VerifyModule, "Stock", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Contain("'tests/Stock/Stock.csproj' was built");
    }

    [Theory]
    [InlineData("Shipping", "No test project belongs to the module 'Shipping': its name would be the name of the module, or the name of the module followed by '.Tests'. Nothing was built or tested.")]
    [InlineData("Orders", "Several test projects belong to the module 'Orders': tests/Orders.Tests/Orders.Tests.csproj, tests/Orders/Orders.csproj. Nothing was built or tested.")]
    public async Task RunAsync_Should_StopBeforeAnyCommand_When_TheModuleHasNoTestProjectOrSeveral(string module, string reason)
    {
        var commands = new ScriptedCommandRunner(_ => new(0, passed));

        var actual = await create(commands).RunAsync(WorkflowNames.VerifyModule, module, TestContext.Current.CancellationToken);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, reason));
        commands.Commands.Should().BeEmpty();
    }

    [Theory]
    [InlineData("build", "build_project", 1)]
    [InlineData("test", "run_tests", 2)]
    public async Task RunAsync_Should_FailWithTheStepAndItsOutput_When_TheBuildOrATestFails(string failing, string step, int commandsRun)
    {
        var commands = new ScriptedCommandRunner(arguments => arguments[0] == failing
            ? new(1, arguments[0] == "test" ? "Failed! - Failed: 1, Passed: 2, Skipped: 0, Total: 3" : "error CS1002: ; expected")
            : new(0, passed));

        var actual = await create(commands).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().StartWith($"The module 'Billing' did not pass: {step} of 'tests/Billing.Tests/Billing.Tests.csproj' ended as Failed.");
        actual.Summary.Should().Contain("Exit code: 1");
        commands.Commands.Should().HaveCount(commandsRun);
    }

    [Fact]
    public async Task RunAsync_Should_Fail_When_TheTestsRanNoTest()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? "Passed! - Failed: 0, Passed: 0, Skipped: 0, Total: 0" : string.Empty));

        var actual = await create(commands).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().StartWith("The module 'Billing' did not pass: run_tests of 'tests/Billing.Tests/Billing.Tests.csproj' ended as Failed.");
    }

    [Fact]
    public async Task RunAsync_Should_Fail_When_TheUserRefusesTheBuild()
    {
        var commands = new ScriptedCommandRunner(_ => new(0, passed));

        var actual = await create(commands, new StubApprovalService(approved: false)).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().StartWith("The module 'Billing' did not pass: build_project of 'tests/Billing.Tests/Billing.Tests.csproj' ended as Denied.");
        commands.Commands.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_Should_RunUnderThePermissionsAndTheAuditLogOfTheHost_AndReportWhatItUsed()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? passed : string.Empty));
        var production = new ProductionOptions(
            new PermissionOptions(PermissionMode.ReadOnly, [PermissionRule.ForTool("build_project", PermissionDecision.Allow)]),
            auditLog: audit);

        var actual = await create(commands, production: production).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        // The permissions decide every step as a call of its own: the rule allowed the build, and the mode refused the tests.
        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().StartWith("The module 'Billing' did not pass: run_tests of 'tests/Billing.Tests/Billing.Tests.csproj' ended as Denied.");
        commands.Commands.Should().ContainSingle().Which.Should().StartWith("dotnet build");
        audit.Of("tool.called").Select(entry => (entry.Data["call"]!.GetValue<string>(), entry.Data["tool"]!.GetValue<string>(), entry.Data["status"]!.GetValue<string>()))
            .Should().Equal(("step-1", "build_project", "Succeeded"), ("step-2", "run_tests", "Denied"));
        audit.Kinds.Should().NotContain("model.called");

        var report = actual.Report!;

        report.ModelCalls.Should().Be(0);
        report.ToolCalls.Should().Be(2);
        report.Cost.Should().Be(0m);
        logger.Events.TakeLast(2).Select(e => e.Kind).Should().Equal(AgentEventKind.UsageReported, AgentEventKind.RunCompleted);
    }

    [Fact]
    public async Task RunAsync_Should_EndAsStoppedByALimit_When_TheToolCallsAreUsedUp()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? passed : string.Empty));
        var production = new ProductionOptions(new PermissionOptions(PermissionMode.Autonomous), new ResourceLimitOptions(maxToolCalls: 1), auditLog: audit);

        var actual = await create(commands, production: production).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.ResourceLimitReached);
        actual.Report.Should().NotBeNull();
        logger.Events.Should().Contain(e => e.Kind == AgentEventKind.LimitReached && e.Message == actual.Summary);
        commands.Commands.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_Should_EndAsFailed_When_TheCommandOfAStepCannotBeRecorded()
    {
        var commands = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "test" ? passed : string.Empty));
        var log = ThrowingAuditLog.AtTheFirst("command.executed");
        var production = new ProductionOptions(new PermissionOptions(PermissionMode.Autonomous), auditLog: log);

        var actual = await create(commands, production: production).RunAsync(WorkflowNames.VerifyModule, "Billing", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The workflow stopped because of an unexpected error: The audit log cannot be written.");
        commands.Commands.Should().ContainSingle().Which.Should().StartWith("dotnet build");
        log.Only("run.completed").Data["status"]!.GetValue<string>().Should().Be("Failed");
    }

    [Theory]
    [InlineData("build", 1)]
    [InlineData("test", 2)]
    public async Task RunAsync_Should_EndAsCancelled_When_ItIsStoppedDuringAStepThatEndsNormally(string during, int commandsRun)
    {
        using var cancellation = new CancellationTokenSource();
        var commands = new ScriptedCommandRunner(arguments =>
        {
            if (arguments[0] == during)
            {
                cancellation.Cancel();
            }

            // The command ends as if nothing had happened: the build succeeds, and every test passes.
            return new(0, arguments[0] == "test" ? passed : string.Empty);
        });

        var actual = await create(commands).RunAsync(WorkflowNames.VerifyModule, "Billing", cancellation.Token);

        // Whatever the step returned, a workflow that was stopped claims nothing and starts no further step: also not after its last step,
        // whose success would otherwise be the success of the workflow.
        actual.Should().Be(new AgentResult(AgentStatus.Cancelled, "The workflow was cancelled."));
        commands.Commands.Should().HaveCount(commandsRun);
        logger.Events.TakeLast(2).Select(e => (e.Kind, e.Message)).Should().Equal(
            (AgentEventKind.ToolCompleted, $"{(during == "build" ? "build_project (step-1)" : "run_tests (step-2)")}: Succeeded"),
            (AgentEventKind.RunCompleted, "Cancelled: The workflow was cancelled."));
    }

    [Fact]
    public async Task RunAsync_Should_EndWithAnOutcome_When_SomethingUnexpectedGoesWrong()
    {
        write("tests/Broken.Tests/Broken.Tests.csproj", "<Project");

        var actual = await create(new ScriptedCommandRunner(_ => new(0, passed))).RunAsync(WorkflowNames.VerifyModule, "Broken", TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().StartWith("The workflow stopped because of an unexpected error: ");
        logger.Events[^1].Kind.Should().Be(AgentEventKind.RunCompleted);
    }

    [Fact]
    public async Task RunAsync_Should_RefuseAWorkflowThatDoesNotExist_AndAnEmptyInput()
    {
        var runner = create(new ScriptedCommandRunner(_ => new(0, passed)));

        var unknown = () => runner.RunAsync("dotnet.format", "Billing", TestContext.Current.CancellationToken);
        var empty = () => runner.RunAsync(WorkflowNames.VerifyModule, " ", TestContext.Current.CancellationToken);

        await unknown.Should().ThrowAsync<ArgumentException>().WithMessage("No workflow is named 'dotnet.format'. The workflows are: dotnet.verify-module.*");
        await empty.Should().ThrowAsync<ArgumentException>();
        logger.Events.Should().BeEmpty();
    }

    [Fact]
    public void Names_Should_ListTheWorkflows() =>
        WorkflowNames.All.Should().Equal("dotnet.verify-module");

    private void write(string relative, string content)
    {
        var path = PathOf(relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private WorkflowRunner create(ICommandRunner commands, IApprovalService? approval = null, ProductionOptions? production = null) =>
        WorkflowRunnerFactory.Create(Root, commands, approval ?? new StubApprovalService(approved: true), logger, new AgentOptions("m"), production);
}
