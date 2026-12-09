using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringTaskRunnerTests : UnitTest
{
    private static readonly AgentResult done = new(AgentStatus.Succeeded, "Done.", 3);

    private readonly CodingSession session = new();
    private readonly SpyAgentLogger logger = new();
    private readonly IAgentRunner loop = Substitute.For<IAgentRunner>();
    private readonly IToolExecutor executor = Substitute.For<IToolExecutor>();
    private readonly FixedTimeProvider time = new(EngineeringTestData.Started);
    private readonly List<ToolCall> baselineCalls = [];

    public EngineeringTaskRunnerTests()
    {
        loop.RunAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns(done);
    }

    [Fact]
    public async Task RunAsync_Should_StartTheTaskAndRunTheLoop()
    {
        var store = new InMemoryTaskCheckpointStore();
        var task = new EngineeringTask("Fix the total.", EngineeringTaskKind.BugFix, id: "task-1");

        var actual = await createRunner(store).RunAsync(task, TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(done);
        await loop.Received(1).RunAsync(task, TestContext.Current.CancellationToken);
        session.TaskKind.Should().Be(EngineeringTaskKind.BugFix);
        store.Saved.Should().ContainSingle().Which.Id.Should().Be("task-1");
        logger.Events.Should().Equal(new AgentEvent(AgentEventKind.TaskStarted, 0, "task-1: bug fix task"));

        // A bug fix shows a failing test instead of a baseline, so the tests do not run before the loop.
        await executor.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(EngineeringTaskKind.Refactoring)]
    [InlineData(EngineeringTaskKind.Migration)]
    [InlineData(EngineeringTaskKind.DependencyUpgrade)]
    [InlineData(EngineeringTaskKind.TestGeneration)]
    public async Task RunAsync_Should_RunTheTestsBeforeTheLoop_When_TheKindStartsFromPassingTests(EngineeringTaskKind kind)
    {
        passBaseline(tests: 12);
        List<int> runsWhenTheLoopStarted = [];
        loop.RunAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            runsWhenTheLoopStarted.Add(session.TestRuns.Count);

            return done;
        });
        var task = new EngineeringTask("Change the code.", kind, id: "task-1");

        var actual = await createRunner().RunAsync(task, TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(done);
        runsWhenTheLoopStarted.Should().Equal(1);
        baselineCalls.Should().ContainSingle();
        baselineCalls[0].Id.Should().Be("baseline");
        baselineCalls[0].Name.Should().Be("run_tests");
        baselineCalls[0].Arguments.GetRawText().Should().Be("{}");
        logger.Events.Select(e => e.Kind).Should().Equal(AgentEventKind.TaskStarted, AgentEventKind.BaselineCompleted);
        logger.Events[1].Message.Should().Be("12 test(s) passed before the first change.");
    }

    [Fact]
    public async Task RunAsync_Should_RunTheBaselineOnTheTargetOfTheTask()
    {
        passBaseline(tests: 12);
        var task = new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring, "tests/Shop.Tests/Shop.Tests.csproj", "task-1");

        await createRunner().RunAsync(task, TestContext.Current.CancellationToken);

        baselineCalls.Should().ContainSingle().Which.Arguments.GetRawText().Should().Be("""{"target":"tests/Shop.Tests/Shop.Tests.csproj"}""");
    }

    [Theory]
    [InlineData(ToolStatus.Failed, "Exit code: 1\n2 failed test(s):\n- Pays: expected 3")]
    [InlineData(ToolStatus.Denied, "The user denied running 'dotnet test'.")]
    public async Task RunAsync_Should_NotStartTheLoop_When_TheTestsDoNotPassBeforeTheFirstChange(ToolStatus status, string output)
    {
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns(call => new ToolResult(call.Arg<ToolCall>().Id, status, output));
        var store = new InMemoryTaskCheckpointStore();
        var task = new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring, id: "task-1");

        var actual = await createRunner(store).RunAsync(task, TestContext.Current.CancellationToken);

        actual.Should().Be(new AgentResult(
            AgentStatus.Failed,
            "A refactoring task starts from tests that pass, so that it can show what it kept working."
            + " The tests did not pass before the first change, so the task was not started."
            + " Make the tests pass or give the task a target whose tests pass, and continue the task."
            + $"{Environment.NewLine}{Environment.NewLine}{output}"));
        await loop.DidNotReceiveWithAnyArgs().RunAsync(default!, TestContext.Current.CancellationToken);
        logger.Events.Should().Equal(
            new AgentEvent(AgentEventKind.TaskStarted, 0, "task-1: refactoring task"),
            new AgentEvent(AgentEventKind.BaselineCompleted, 0, "The tests did not pass before the first change."),
            new AgentEvent(AgentEventKind.CheckpointSaved, 0, "The state of the task was saved."));

        // The outcome is in the checkpoint, so the task can be continued after the tests were repaired.
        store.Saved[^1].Status.Should().Be(AgentStatus.Failed);
        store.Saved[^1].Summary.Should().Be(actual.Summary);
    }

    [Fact]
    public async Task RunAsync_Should_ShortenTheOutputOfAFailedBaseline()
    {
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns(new ToolResult("baseline", ToolStatus.Failed, new string('x', 5_000)));

        var actual = await createRunner().RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring), TestContext.Current.CancellationToken);

        actual.Summary.Should().EndWith($"{new string('x', 2_000)} [...]");
    }

    [Fact]
    public async Task RunAsync_Should_ReturnCancelled_AndSaveTheState_When_TheBaselineIsCancelled()
    {
        using var source = new CancellationTokenSource();
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns<Task<ToolResult>>(async _ =>
        {
            await source.CancelAsync();

            throw new OperationCanceledException(source.Token);
        });
        var store = new InMemoryTaskCheckpointStore();

        var actual = await createRunner(store).RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring, id: "task-1"), source.Token);

        actual.Should().Be(new AgentResult(AgentStatus.Cancelled, "The run was cancelled."));
        await loop.DidNotReceiveWithAnyArgs().RunAsync(default!, TestContext.Current.CancellationToken);
        store.Saved[^1].Status.Should().Be(AgentStatus.Cancelled);
        logger.Events.Select(e => e.Kind).Should().Equal(AgentEventKind.TaskStarted, AgentEventKind.CheckpointSaved);
    }

    [Fact]
    public async Task RunAsync_Should_EndTheTaskAsStoppedByALimit_AndSaveTheState_When_ALimitIsUsedUpDuringTheBaseline()
    {
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns<Task<ToolResult>>(_ => throw new ResourceLimitException("tool calls", "The run reached its limit of 1 tool calls: it used 1."));
        var store = new InMemoryTaskCheckpointStore();

        var actual = await createRunner(store).RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring, id: "task-1"), TestContext.Current.CancellationToken);

        actual.Should().Be(new AgentResult(AgentStatus.ResourceLimitReached, "The run reached its limit of 1 tool calls: it used 1."));
        await loop.DidNotReceiveWithAnyArgs().RunAsync(default!, TestContext.Current.CancellationToken);
        store.Saved[^1].Status.Should().Be(AgentStatus.ResourceLimitReached);
    }

    [Fact]
    public async Task RunAsync_Should_PassACancellationOn_When_ItDoesNotComeFromTheTokenOfTheRun()
    {
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns<Task<ToolResult>>(_ => throw new OperationCanceledException("cancelled by the tool"));

        var act = () => createRunner().RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>().WithMessage("cancelled by the tool");
    }

    [Fact]
    public async Task RunAsync_Should_ReportACheckpointThatCannotBeSaved_AndKeepTheOutcome()
    {
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns(new ToolResult("baseline", ToolStatus.Failed, "failed"));
        var store = new InMemoryTaskCheckpointStore();
        var runner = createRunner(store);

        // The first checkpoint is saved when the task starts; the disk fills up while the tests run.
        executor.When(tools => tools.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())).Do(_ => store.SaveFailure = new IOException("The disk is full."));

        var actual = await runner.RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.Failed);
        logger.Events[^1].Should().Be(new AgentEvent(AgentEventKind.CheckpointFailed, 0, "The state of the task could not be saved: The disk is full."));
    }

    [Fact]
    public async Task RunAsync_Should_NotRunTheTestsBeforeTheLoop_When_TheHostTurnedTheBaselineOff()
    {
        var runner = createRunner(options: new EngineeringOptions("tasks", runBaselineTests: false, timeProvider: time));

        var actual = await runner.RunAsync(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring), TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(done);
        await executor.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RunAsync_Should_Throw_AndStayUsable_When_TheIdentifierIsInUse()
    {
        var store = new InMemoryTaskCheckpointStore(EngineeringTestData.Checkpoint("task-1"));
        var runner = createRunner(store);

        var act = () => runner.RunAsync(new EngineeringTask("Fix the total.", id: "task-1"), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("A task with the identifier 'task-1' already has a checkpoint.*");
        logger.Events.Should().BeEmpty();

        // Nothing was started, so the same runner can start the task under another identifier.
        var actual = await runner.RunAsync(new EngineeringTask("Fix the total.", id: "task-2"), TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(done);
    }

    [Fact]
    public async Task RunAsync_Should_Throw_When_TaskIsNull()
    {
        var act = () => createRunner().RunAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ResumeAsync_Should_RestoreTheTaskAndRunTheLoop()
    {
        var earlier = EngineeringTestData.Checkpoint("task-1", EngineeringTaskKind.Refactoring);
        var store = new InMemoryTaskCheckpointStore(earlier);
        EngineeringTask? continued = null;
        loop.RunAsync(Arg.Do<IAgentTask>(task => continued = (EngineeringTask)task), Arg.Any<CancellationToken>()).Returns(done);

        var actual = await createRunner(store).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(done);
        continued.Should().Be(new EngineeringTask(earlier.Description, EngineeringTaskKind.Refactoring, "Shop.slnx", "task-1"));
        session.Plan.Should().Equal(earlier.Plan);
        session.EarlierOutcome.Should().StartWith("It ended with IterationLimitReached");
        logger.Events.Should().Equal(new AgentEvent(AgentEventKind.TaskResumed, 0, "task-1: refactoring task"));

        // The checkpoint has the baseline of the first run, and after a change the tests of before cannot be run any more.
        await executor.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ResumeAsync_Should_NotRunABaseline_When_TheTaskChangedFilesWithoutOne()
    {
        var earlier = EngineeringTestData.Checkpoint("task-1", EngineeringTaskKind.Refactoring) with { TestRuns = [] };

        await createRunner(new InMemoryTaskCheckpointStore(earlier)).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        await executor.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, TestContext.Current.CancellationToken);
        await loop.ReceivedWithAnyArgs(1).RunAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ResumeAsync_Should_RunTheBaseline_When_TheEarlierRunStoppedBeforeIt()
    {
        passBaseline(tests: 12);
        var earlier = EngineeringTestData.Checkpoint("task-1", EngineeringTaskKind.Refactoring, status: null) with { TestRuns = [], ChangedPaths = [], ReviewBaseCommit = null };

        await createRunner(new InMemoryTaskCheckpointStore(earlier)).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        baselineCalls.Should().ContainSingle().Which.Arguments.GetRawText().Should().Be("""{"target":"Shop.slnx"}""");
        logger.Events.Select(e => e.Kind).Should().Equal(AgentEventKind.TaskResumed, AgentEventKind.BaselineCompleted);
    }

    [Fact]
    public async Task ResumeAsync_Should_Throw_When_TheTaskHasNoCheckpoint()
    {
        var act = () => createRunner().ResumeAsync("unknown", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("No checkpoint of a task with the identifier 'unknown' exists.");
        logger.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_And_ResumeAsync_Should_Throw_When_TheRunnerAlreadyWorkedOnATask()
    {
        var runner = createRunner(new InMemoryTaskCheckpointStore(EngineeringTestData.Checkpoint("earlier")));
        await runner.RunAsync(new EngineeringTask("Fix the total.", id: "task-1"), TestContext.Current.CancellationToken);

        var runAgain = () => runner.RunAsync(new EngineeringTask("Fix the tax.", id: "task-2"), TestContext.Current.CancellationToken);
        var resume = () => runner.ResumeAsync("earlier", TestContext.Current.CancellationToken);

        const string expected = "The runner already worked on a task. Create a new runner for another task and for continuing a task.";

        await runAgain.Should().ThrowAsync<InvalidOperationException>().WithMessage(expected);
        await resume.Should().ThrowAsync<InvalidOperationException>().WithMessage(expected);
        await loop.ReceivedWithAnyArgs(1).RunAsync(default!, TestContext.Current.CancellationToken);
    }

    private EngineeringTaskRunner createRunner(InMemoryTaskCheckpointStore? store = null, EngineeringOptions? options = null) =>
        new(
            loop,
            executor,
            new TaskCheckpointer(store ?? new InMemoryTaskCheckpointStore(), session, time),
            session,
            logger,
            options ?? new EngineeringOptions("tasks", timeProvider: time));

    // The test tool records its run in the session, as the real tool does.
    private void passBaseline(int tests) =>
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var toolCall = call.Arg<ToolCall>();

            baselineCalls.Add(toolCall);
            session.RecordTests(true, tests);
            session.RecordTestRun(new TestRunRecord(session.ChangedPaths.Count, string.Empty, string.Empty, true, tests, []), []);

            return new ToolResult(toolCall.Id, ToolStatus.Succeeded, "Exit code: 0");
        });
}
