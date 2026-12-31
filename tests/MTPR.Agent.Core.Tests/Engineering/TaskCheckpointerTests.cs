using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class TaskCheckpointerTests : UnitTest
{
    private readonly CodingSession session = new();
    private readonly FixedTimeProvider time = new(EngineeringTestData.Started);
    private readonly EngineeringTask task = new("Rename Order to PurchaseOrder.", EngineeringTaskKind.Refactoring, "Shop.slnx", "task-1");

    [Fact]
    public async Task BeginAsync_Should_SaveTheFirstCheckpoint_AndSetTheKindOfTheSession()
    {
        var store = new InMemoryTaskCheckpointStore();

        await new TaskCheckpointer(store, session, time).BeginAsync(task, TestContext.Current.CancellationToken);

        session.TaskKind.Should().Be(EngineeringTaskKind.Refactoring);
        store.Saved.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new TaskCheckpoint(
                "task-1",
                "Rename Order to PurchaseOrder.",
                EngineeringTaskKind.Refactoring,
                "Shop.slnx",
                Status: null,
                Summary: string.Empty,
                Runs: 1,
                Iterations: 0,
                EngineeringTestData.Started,
                EngineeringTestData.Started,
                [],
                string.Empty,
                [],
                ReviewBaseCommit: null,
                [],
                [],
                PullRequest: null));
    }

    [Fact]
    public async Task BeginAsync_Should_Throw_AndLeaveTheCheckpointAlone_When_TheIdentifierIsInUse()
    {
        var existing = EngineeringTestData.Checkpoint();
        var store = new InMemoryTaskCheckpointStore(existing);

        var act = () => new TaskCheckpointer(store, session, time).BeginAsync(task, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("A task with the identifier 'task-1' already has a checkpoint. Continue that task, or start this one with another identifier.");
        store.Saved.Should().BeEmpty();
        session.TaskKind.Should().Be(EngineeringTaskKind.General);
    }

    [Fact]
    public async Task BeginAsync_Should_Throw_When_TaskIsNull()
    {
        var act = () => new TaskCheckpointer(new InMemoryTaskCheckpointStore(), session, time).BeginAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task SaveAsync_Should_SaveTheStateOfTheSession_WhileTheRunIsInProgress()
    {
        var store = new InMemoryTaskCheckpointStore();
        var checkpointer = new TaskCheckpointer(store, session, time);
        await checkpointer.BeginAsync(task, TestContext.Current.CancellationToken);

        PlanStep[] plan = [new("Rename the type", PlanStepStatus.InProgress)];
        var run = new TestRunRecord(0, "Shop.slnx", string.Empty, true, 12, []);
        var upgrade = new PackageUpgrade("Serilog", "3.1.1", "4.0.0");
        var draft = new PullRequestDraft("Title", "Body");
        session.SetPlan(plan);
        session.SetProgressNotes("Renamed the type.");
        session.RecordTestRun(run, []);
        session.SetReviewBaseCommit("abc");
        session.RecordChange("src/Order.cs");
        session.RecordChange("src/Order.cs");
        session.RecordChange();
        session.RecordPackageUpgrade(upgrade);
        session.SetPullRequest(draft);
        time.Now = EngineeringTestData.Started.AddMinutes(5);

        await checkpointer.SaveAsync(task, null, 3, TestContext.Current.CancellationToken);

        store.Saved[^1].Should().BeEquivalentTo(
            new TaskCheckpoint(
                "task-1",
                "Rename Order to PurchaseOrder.",
                EngineeringTaskKind.Refactoring,
                "Shop.slnx",
                Status: null,
                Summary: string.Empty,
                Runs: 1,
                Iterations: 3,
                EngineeringTestData.Started,
                EngineeringTestData.Started.AddMinutes(5),
                plan,
                "Renamed the type.",
                ["src/Order.cs", string.Empty],
                "abc",
                [run],
                [upgrade],
                draft),
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task SaveAsync_Should_SaveTheOutcome_When_TheRunEnded()
    {
        var store = new InMemoryTaskCheckpointStore();
        var checkpointer = new TaskCheckpointer(store, session, time);
        await checkpointer.BeginAsync(task, TestContext.Current.CancellationToken);

        await checkpointer.SaveAsync(task, new AgentResult(AgentStatus.Succeeded, "Renamed.", 7), 7, TestContext.Current.CancellationToken);

        store.Saved[^1].Status.Should().Be(AgentStatus.Succeeded);
        store.Saved[^1].Summary.Should().Be("Renamed.");
        store.Saved[^1].Iterations.Should().Be(7);
    }

    [Fact]
    public async Task SaveAsync_Should_Throw_When_NoTaskWasStartedOrRestored()
    {
        var act = () => new TaskCheckpointer(new InMemoryTaskCheckpointStore(), session, time).SaveAsync(task, null, 1, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("The state of a task is saved after the task was started or restored.");
    }

    [Fact]
    public async Task ResumeAsync_Should_RestoreTheSession_AndReturnTheTaskAsItWasStarted()
    {
        var earlier = EngineeringTestData.Checkpoint();
        var store = new InMemoryTaskCheckpointStore(earlier);
        time.Now = EngineeringTestData.Started.AddHours(2);

        var actual = await new TaskCheckpointer(store, session, time).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        actual.Should().Be(new EngineeringTask(earlier.Description, EngineeringTaskKind.BugFix, "Shop.slnx", "task-1"));
        session.TaskKind.Should().Be(EngineeringTaskKind.BugFix);
        session.Plan.Should().Equal(earlier.Plan);
        session.ProgressNotes.Should().Be(earlier.ProgressNotes);
        session.ChangedPaths.Should().Equal(earlier.ChangedPaths);
        session.ReviewBaseCommit.Should().Be(earlier.ReviewBaseCommit);
        session.TestRuns.Should().Equal(earlier.TestRuns);
        session.PackageUpgrades.Should().Equal(earlier.PackageUpgrades);
        session.EarlierOutcome.Should().Be("It ended with IterationLimitReached: Stopped after 25 iterations without completing the task.");

        // The pull request described the state of the earlier run, and nothing of that run counts as verified.
        session.PullRequest.Should().BeNull();
        session.Tests.Should().Be(VerificationState.NotRun);
    }

    [Theory]
    [InlineData("tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData("./tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData(@"tests\Shop.Tests\Shop.Tests.csproj")]
    [InlineData("tests//Shop.Tests/Shop.Tests.csproj")]
    public async Task Resume_Should_RecognizeTheBaselineTarget_WhenItsPathIsWrittenAnotherWay(string written)
    {
        // A checkpoint of an earlier version holds the target of a run in the words of whoever asked for the run.
        var earlier = EngineeringTestData.Checkpoint(kind: EngineeringTaskKind.Refactoring) with
        {
            Target = written,
            TestRuns = [new(0, written, string.Empty, true, 5, [])]
        };
        var criteria = new EngineeringCompletionCriteria(new StubCompletionCriteria(), workspaceRoot: Path.Combine(Path.GetTempPath(), "workspace"));
        await new TaskCheckpointer(new InMemoryTaskCheckpointStore(earlier), session, time).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        var afterResume = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        session.RecordTestRun(new(session.ChangedPaths.Count, "tests/Shop.Tests/Shop.Tests.csproj", string.Empty, true, 5, []), []);
        var afterRun = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        // The baseline of the earlier run stays the measure, and the run after it counts, however the earlier run wrote the target.
        afterResume.Should().Equal(
            $"The baseline of the task ran the tests of '{written}', and they did not run since the last change."
            + " Run them with run_tests, so that the task can show what it kept working.");
        afterRun.Should().BeEmpty();
    }

    [Fact]
    public async Task ResumeAsync_Should_MarkTheTaskAsInProgressAgain()
    {
        var earlier = EngineeringTestData.Checkpoint();
        var store = new InMemoryTaskCheckpointStore(earlier);
        time.Now = EngineeringTestData.Started.AddHours(2);

        await new TaskCheckpointer(store, session, time).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        store.Saved.Should().ContainSingle().Which.Should().BeEquivalentTo(
            earlier with
            {
                Status = null,
                Summary = string.Empty,
                Runs = 2,
                UpdatedAt = EngineeringTestData.Started.AddHours(2),
                PullRequest = null
            });
    }

    [Fact]
    public async Task SaveAsync_Should_AddTheIterationsOfTheNewRun_ToThoseOfTheEarlierRuns()
    {
        var store = new InMemoryTaskCheckpointStore(EngineeringTestData.Checkpoint());
        var checkpointer = new TaskCheckpointer(store, session, time);
        var resumed = await checkpointer.ResumeAsync("task-1", TestContext.Current.CancellationToken);

        await checkpointer.SaveAsync(resumed, new AgentResult(AgentStatus.Succeeded, "Fixed.", 4), 4, TestContext.Current.CancellationToken);

        store.Saved[^1].Iterations.Should().Be(29);
        store.Saved[^1].Runs.Should().Be(2);
        store.Saved[^1].CreatedAt.Should().Be(EngineeringTestData.Started);
        store.Saved[^1].ChangedPaths.Should().Equal("tests/Shop.Tests/OrderTests.cs", "src/Shop/OrderCalculator.cs");
    }

    [Fact]
    public async Task ResumeAsync_Should_SayThatTheEarlierRunWasInterrupted_When_ItLeftNoOutcome()
    {
        var store = new InMemoryTaskCheckpointStore(EngineeringTestData.Checkpoint(status: null));

        await new TaskCheckpointer(store, session, time).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        session.EarlierOutcome.Should().Be("It was interrupted before it ended.");
    }

    [Fact]
    public async Task ResumeAsync_Should_Throw_When_TheTaskHasNoCheckpoint()
    {
        var act = () => new TaskCheckpointer(new InMemoryTaskCheckpointStore(), session, time).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("No checkpoint of a task with the identifier 'task-1' exists.");
    }

    [Fact]
    public async Task ResumeAsync_Should_Throw_AndRestoreNothing_When_TheTaskIsComplete()
    {
        var store = new InMemoryTaskCheckpointStore(EngineeringTestData.Checkpoint(status: AgentStatus.Succeeded));

        var act = () => new TaskCheckpointer(store, session, time).ResumeAsync("task-1", TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("The task 'task-1' is complete; there is nothing to continue.");
        session.EarlierOutcome.Should().BeNull();
        store.Saved.Should().BeEmpty();
    }
}
