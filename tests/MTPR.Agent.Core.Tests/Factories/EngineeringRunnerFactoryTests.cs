using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.Engineering;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Factories;

/// <summary>
/// Runs the engineering agent as it is assembled in production. The language model and the commands are scripted.
/// </summary>
public sealed class EngineeringRunnerFactoryTests : WorkspaceTestBase
{
    private const string passedTests = "Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3";

    private readonly SpyAgentLogger logger = new();
    private readonly RecordingApprovalService approval = new();
    private readonly FixedTimeProvider time = new(EngineeringTestData.Started);

    private string workspace => PathOf("workspace");

    private string checkpoints => PathOf(Path.Combine("state", "tasks"));

    [Fact]
    public void CreateForEngineering_Should_Throw_When_TheCheckpointDirectoryLiesInsideTheWorkspace()
    {
        var act = () => createRunner(new StubLanguageModel(), options: new EngineeringOptions(Path.Combine(workspace, ".tasks")));

        act.Should().Throw<ArgumentException>()
            .WithMessage("The checkpoint directory must lie outside the workspace, because every file inside the workspace is part of the changes of a task.*");
    }

    [Fact]
    public void CreateForEngineering_Should_Throw_When_ArgumentsAreMissing()
    {
        var withoutOptions = () => AgentRunnerFactory.CreateForEngineering(
            new StubLanguageModel(), workspace, new StubCommandRunner(), new CommandAllowListPolicy(["git"]), approval, logger, new AgentOptions("m"), null!);
        var withoutWorkspace = () => AgentRunnerFactory.CreateForEngineering(
            new StubLanguageModel(), " ", new StubCommandRunner(), new CommandAllowListPolicy(["git"]), approval, logger, new AgentOptions("m"), new EngineeringOptions(checkpoints));

        withoutOptions.Should().Throw<ArgumentNullException>();
        withoutWorkspace.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task RunAsync_Should_PutTheWorkflowOfTheKind_BetweenTheInstructionsAndTheKnowledge()
    {
        var model = new StubLanguageModel(respond("Done."));
        var contextBuilder = Substitute.For<IContextBuilder>();
        contextBuilder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns("Workspace knowledge. The workspace has one project.");
        var knowledge = new WorkspaceKnowledge([new StubTool("find_symbols")], contextBuilder, runJournal: null);
        var extensions = new StubExtensionCatalog(
            [new StubTool("sample__greet")],
            sections: [new ExtensionContextSection("sample", "Greetings", "Call sample__greet to greet a person.")]);
        var runner = createRunner(model, maxIterations: 1, extensions: extensions, knowledge: knowledge);

        await runner.RunAsync(new EngineeringTask("Fix the total.", EngineeringTaskKind.BugFix, "tests/Shop.Tests.csproj"), TestContext.Current.CancellationToken);

        var instructions = model.Conversations[0][0].Content;
        string[] parts =
        [
            "- complete_task:",
            "- record_progress:",
            "- find_untested_code:",
            "- list_packages:",
            "- update_package:",
            "- prepare_pull_request:",
            "- find_symbols: Stub tool find_symbols",
            "- sample__greet: Stub tool sample__greet",
            "Coding workflow.",
            "Engineering task of the kind 'bug fix'.",
            "The target of the task is 'tests/Shop.Tests.csproj'.",
            "Engineering workflow for a bug:",
            "Workspace knowledge. The workspace has one project.",
            "Extension context.",
            "## sample: Greetings"
        ];

        parts.Select(part => instructions.IndexOf(part, StringComparison.Ordinal)).Should().BeInAscendingOrder().And.NotContain(-1);
        model.Conversations[0][1].Should().Be(new ChatMessage(ChatRole.User, "Fix the total."));
    }

    [Fact]
    public async Task RunAsync_Should_GiveAGeneralTaskTheInstructionsOfACodingTask()
    {
        var engineeringModel = new StubLanguageModel(respond("Done."));
        var codingModel = new StubLanguageModel(respond("Done."));
        var coding = AgentRunnerFactory.CreateForCoding(
            codingModel, workspace, new StubCommandRunner(), new CommandAllowListPolicy(["git"]), approval, logger, new AgentOptions("m", maxIterations: 1));

        await createRunner(engineeringModel, maxIterations: 1).RunAsync(new EngineeringTask("Add a README."), TestContext.Current.CancellationToken);
        await coding.RunAsync(new AgentTask("Add a README."), TestContext.Current.CancellationToken);

        engineeringModel.Conversations[0].Should().Equal(codingModel.Conversations[0]);
    }

    [Fact]
    public async Task RunAsync_Should_RejectTheFinalAnswerOfABugFix_UntilTheBugWasReproduced()
    {
        var model = new StubLanguageModel(respond("The bug is fixed."), respond("It really is."));
        var runner = createRunner(model, maxIterations: 2);

        var actual = await runner.RunAsync(new EngineeringTask("Fix the total.", EngineeringTaskKind.BugFix), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        model.Conversations[1][^1].Content.Should()
            .StartWith("The task is not complete yet. Fix the following before the final answer:")
            .And.Contain("- The build must pass after the last change (current state: NotRun).")
            .And.Contain("- The bug was not reproduced: no test failed during the task.")
            .And.Contain("- The cause of the bug was not recorded. Describe it with record_progress.")
            .And.NotContain("pull request");
    }

    [Fact]
    public async Task RunAsync_Should_NeedAPullRequest_When_TheHostRequiresOne()
    {
        var model = new StubLanguageModel(respond("Done."), respond("Done."));
        var runner = createRunner(model, maxIterations: 2, options: new EngineeringOptions(checkpoints, requirePullRequest: true, timeProvider: time));

        await runner.RunAsync(new EngineeringTask("Add a README."), TestContext.Current.CancellationToken);

        model.Conversations[0][0].Content.Should()
            .EndWith("Completion needs a pull request: prepare it with prepare_pull_request after the last test run and the review.");
        model.Conversations[1][^1].Content.Should()
            .EndWith("- No pull request is prepared for the current changes. Call prepare_pull_request after the last test run and the review.");
    }

    [Fact]
    public async Task RunAsync_Should_RunTheTestsBeforeTheFirstChange_ThroughTheTestTool()
    {
        var commands = new ScriptedCommandRunner(command => new CommandResult(0, command[0] == "test" ? passedTests : string.Empty));
        var model = new StubLanguageModel(respond("Done."));
        var runner = createRunner(model, maxIterations: 1, commands: commands);

        await runner.RunAsync(
            new EngineeringTask("Rename Order to PurchaseOrder.", EngineeringTaskKind.Refactoring, "tests/Shop.Tests.csproj", "rename-order"),
            TestContext.Current.CancellationToken);

        // The user approves the run like every other test run, and the model starts with its result.
        approval.Requests.Should().ContainSingle().Which.Action.Should().Be("run_tests");
        commands.Commands.Should().Contain(command => command.StartsWith($"dotnet test --nologo {Path.Combine(workspace, "tests", "Shop.Tests.csproj")}", StringComparison.Ordinal));
        model.Conversations[0][0].Content.Should().Contain(
            "Before the first change 3 test(s) of 'tests/Shop.Tests.csproj' passed. That run is the baseline of the task: completion compares it with a run of the same tests.");
        logger.Events.Select(e => e.Kind).Should().StartWith([AgentEventKind.TaskStarted, AgentEventKind.BaselineCompleted, AgentEventKind.RunStarted]);
        logger.Events[0].Message.Should().Be("rename-order: refactoring task");

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("rename-order", TestContext.Current.CancellationToken);

        checkpoint!.TestRuns.Should().BeEquivalentTo([new TestRunRecord(0, "tests/Shop.Tests.csproj", string.Empty, true, 3, [])]);
    }

    [Fact]
    public async Task RunAsync_Should_NotCallTheModel_When_TheTestsFailBeforeTheFirstChange()
    {
        const string output = "  Failed Shop.OrderTests.Pays [2 ms]\n  Error Message:\n   Expected 3.\nFailed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3";
        var commands = new ScriptedCommandRunner(command => command[0] == "test" ? new CommandResult(1, output) : new CommandResult(0, string.Empty));
        var model = new StubLanguageModel();
        var runner = createRunner(model, commands: commands);

        var actual = await runner.RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring, id: "rename-order"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should()
            .StartWith("A refactoring task starts from tests that pass")
            .And.Contain("1 failed test(s):")
            .And.Contain("- Shop.OrderTests.Pays: Expected 3.");
        model.RequestCount.Should().Be(0);

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("rename-order", TestContext.Current.CancellationToken);

        checkpoint!.Status.Should().Be(AgentStatus.Failed);
        checkpoint.TestRuns.Should().ContainSingle().Which.FailedTests.Should().Equal("Shop.OrderTests.Pays");
    }

    [Fact]
    public async Task ResumeAsync_Should_ContinueTheTask_InANewRunnerThatOnlyHasTheCheckpoint()
    {
        var first = new StubLanguageModel(
            respond(toolCall("update_plan", """{"steps":[{"description":"Reproduce the bug","status":"done"},{"description":"Fix the cause","status":"pending"}]}""")),
            respond(toolCall("record_progress", """{"notes":"The discount is applied twice in OrderCalculator.Total."}""")));
        var task = new EngineeringTask("Orders with a discount get the wrong total.", EngineeringTaskKind.BugFix, id: "discount");

        var stopped = await createRunner(first, maxIterations: 2).RunAsync(task, TestContext.Current.CancellationToken);

        stopped.Status.Should().Be(AgentStatus.IterationLimitReached);
        logger.Events.Select(e => e.Kind).Should().EndWith([AgentEventKind.RunCompleted, AgentEventKind.CheckpointSaved]);

        // The next runner is a new process: it has the checkpoint directory and nothing else of the first run.
        time.Now = EngineeringTestData.Started.AddHours(1);
        var second = new StubLanguageModel(respond("Still working."));

        var continued = await createRunner(second, maxIterations: 1).ResumeAsync("discount", TestContext.Current.CancellationToken);

        continued.Status.Should().Be(AgentStatus.IterationLimitReached);
        second.Conversations[0][1].Should().Be(new ChatMessage(ChatRole.User, "Orders with a discount get the wrong total."));
        second.Conversations[0][0].Content.Should().Contain(
            string.Join(
                Environment.NewLine,
                "The task is continued. An earlier run worked on it. It ended with IterationLimitReached: Stopped after 2 iterations without completing the task.",
                "The conversation of that run is gone. This is what it left:",
                "Plan:",
                "- [done] Reproduce the bug",
                "- [pending] Fix the cause",
                "Progress notes:",
                "The discount is applied twice in OrderCalculator.Total.",
                "No file was changed."));
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.TaskResumed, 0, "discount: bug fix task"));

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("discount", TestContext.Current.CancellationToken);

        checkpoint.Should().BeEquivalentTo(
            new TaskCheckpoint(
                "discount",
                "Orders with a discount get the wrong total.",
                EngineeringTaskKind.BugFix,
                string.Empty,
                AgentStatus.IterationLimitReached,
                "Stopped after 1 iterations without completing the task.",
                Runs: 2,
                Iterations: 3,
                EngineeringTestData.Started,
                EngineeringTestData.Started.AddHours(1),
                [new PlanStep("Reproduce the bug", PlanStepStatus.Done), new PlanStep("Fix the cause", PlanStepStatus.Pending)],
                "The discount is applied twice in OrderCalculator.Total.",
                [],
                ReviewBaseCommit: null,
                [],
                [],
                PullRequest: null));
    }

    [Fact]
    public async Task RunAsync_Should_SaveTheStateWhileTheTaskRuns()
    {
        List<int> savedIterations = [];
        var store = new FileTaskCheckpointStore(checkpoints);
        var watching = new DelegateTool("sample__watch", async (call, token) =>
        {
            savedIterations.Add((await store.FindAsync("watched", token))!.Iterations);

            return new ToolResult(call.Id, ToolStatus.Succeeded, "watched");
        });
        var model = new StubLanguageModel(
            respond(toolCall("sample__watch", "{}")),
            respond(toolCall("sample__watch", "{}")),
            respond(toolCall("sample__watch", "{}")));
        var runner = createRunner(model, maxIterations: 3, extensions: new StubExtensionCatalog([watching]));

        await runner.RunAsync(new EngineeringTask("Add a README.", id: "watched"), TestContext.Current.CancellationToken);

        // Every iteration finds the state of the iterations before it, so an interrupted process loses at most one iteration.
        savedIterations.Should().Equal(0, 1, 2);
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    private EngineeringTaskRunner createRunner(
        StubLanguageModel model,
        int maxIterations = 25,
        ICommandRunner? commands = null,
        EngineeringOptions? options = null,
        StubExtensionCatalog? extensions = null,
        WorkspaceKnowledge? knowledge = null) =>
        AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            commands ?? new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            approval,
            logger,
            new AgentOptions("m", maxIterations),
            options ?? new EngineeringOptions(checkpoints, timeProvider: time),
            extensions,
            knowledge);
}
