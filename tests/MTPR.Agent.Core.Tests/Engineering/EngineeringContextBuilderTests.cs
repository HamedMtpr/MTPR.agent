using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringContextBuilderTests : UnitTest
{
    private const string continued = "The task is continued. An earlier run worked on it.";

    private readonly CodingSession session = new();

    [Fact]
    public async Task BuildAsync_Should_NameTheKindAndGiveItsWorkflow()
    {
        var actual = await build(new EngineeringTask("Fix the total.", EngineeringTaskKind.BugFix));

        actual.Should().Be(
            $"Engineering task of the kind 'bug fix'.{Environment.NewLine}{Environment.NewLine}{EngineeringWorkflow.Describe(EngineeringTaskKind.BugFix)}");
    }

    [Fact]
    public async Task BuildAsync_Should_ReturnNothing_When_AGeneralTaskHasNothingOfItsOwn()
    {
        var actual = await build(new EngineeringTask("Add a README."));

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildAsync_Should_ReturnNothing_When_TheTaskIsNotAnEngineeringTask()
    {
        session.Restore([], "notes", [], null, [], [], "It was interrupted before it ended.");

        var actual = await new EngineeringContextBuilder(session, requirePullRequest: true)
            .BuildAsync(new AgentTask("Add a README."), TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildAsync_Should_NameTheTarget()
    {
        var actual = await build(new EngineeringTask("Add a README.", target: " src/Shop/Shop.csproj "));

        actual.Should().Be("The target of the task is 'src/Shop/Shop.csproj'. Pass it as the target of build_project and run_tests.");
    }

    [Fact]
    public async Task BuildAsync_Should_NameTheTargetOfTheVerification_When_TheAgentIsOfferedVerifyChange()
    {
        var actual = await new EngineeringContextBuilder(session, verifyChange: true)
            .BuildAsync(new EngineeringTask("Add a README.", target: "src/Shop/Shop.csproj"), TestContext.Current.CancellationToken);

        actual.Should().Be("The target of the task is 'src/Shop/Shop.csproj'. Pass it as the target of build_project, run_tests and verify_change.");
    }

    [Fact]
    public async Task BuildAsync_Should_SayThatCompletionNeedsAPullRequest_When_TheHostRequiresOne()
    {
        var actual = await new EngineeringContextBuilder(session, requirePullRequest: true)
            .BuildAsync(new EngineeringTask("Add a README."), TestContext.Current.CancellationToken);

        actual.Should().Be("Completion needs a pull request: prepare it with prepare_pull_request after the last test run and the review.");
    }

    [Fact]
    public async Task BuildAsync_Should_ReportTheBaseline_When_TheKindStartsFromPassingTests()
    {
        session.RecordTestRun(new TestRunRecord(0, "Shop.slnx", string.Empty, true, 42, []), []);

        var actual = await build(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring, "Shop.slnx"));

        actual.Should().StartWith(
            string.Join(
                Environment.NewLine,
                "Engineering task of the kind 'refactoring'.",
                "The target of the task is 'Shop.slnx'. Pass it as the target of build_project and run_tests.",
                "Before the first change 42 test(s) of 'Shop.slnx' passed. That run is the baseline of the task: completion compares it with a run of the same tests.",
                string.Empty,
                "Engineering workflow for a refactoring."));
    }

    [Fact]
    public async Task BuildAsync_Should_ReportTheBaselineOfTheWholeWorkspace_When_TheTaskHasNoTarget()
    {
        session.RecordTestRun(new TestRunRecord(0, string.Empty, string.Empty, true, 42, []), []);

        var actual = await build(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring));

        actual.Should().Contain("Before the first change 42 test(s) of the whole workspace passed.");
    }

    [Fact]
    public async Task BuildAsync_Should_SayThatThereIsNoBaselineOfPassingTests_When_TheTestsFailedBeforeTheFirstChange()
    {
        session.RecordTestRun(new TestRunRecord(0, string.Empty, string.Empty, false, 42, ["Shop.Tests.OrderTests.Total"]), []);

        var actual = await build(new EngineeringTask("Rename Order.", EngineeringTaskKind.Refactoring));

        actual.Should().Contain("Before the first change the tests failed, so the task has no baseline of passing tests.");
    }

    [Theory]
    [InlineData(EngineeringTaskKind.BugFix, true)]
    [InlineData(EngineeringTaskKind.Refactoring, false)]
    public async Task BuildAsync_Should_ReportNoBaseline_When_TheKindNeedsNone_OrNoRunHappenedBeforeTheFirstChange(EngineeringTaskKind kind, bool ranBeforeTheChange)
    {
        session.RecordTestRun(new TestRunRecord(ranBeforeTheChange ? 0 : 1, string.Empty, string.Empty, true, 42, []), []);

        var actual = await build(new EngineeringTask("Change the code.", kind));

        actual.Should().NotContain("Before the first change");
    }

    [Fact]
    public async Task BuildAsync_Should_TellWhatTheEarlierRunLeft_When_TheTaskIsContinued()
    {
        session.Restore(
            [new("Reproduce the bug", PlanStepStatus.Done), new("Fix the cause", PlanStepStatus.InProgress), new("Run all tests", PlanStepStatus.Pending)],
            $"The discount is applied twice.{Environment.NewLine}The fix belongs in OrderCalculator.",
            ["tests/OrderTests.cs", "src/OrderCalculator.cs", "tests/OrderTests.cs", string.Empty],
            "abc",
            [
                new TestRunRecord(1, string.Empty, "FullyQualifiedName~Discount", false, 1, ["Shop.Tests.OrderTests.Discount"]),
                new TestRunRecord(2, string.Empty, string.Empty, false, 12, ["Shop.Tests.OrderTests.Discount", "Shop.Tests.OrderTests.Tax"])
            ],
            [new PackageUpgrade("Serilog", "3.1.1", "4.0.0"), new PackageUpgrade("Polly", "7.0.0", "8.2.0")],
            "It ended with IterationLimitReached: Stopped after 25 iterations without completing the task.");

        var actual = await build(new EngineeringTask("Fix the total.", EngineeringTaskKind.BugFix));

        actual.Should().EndWith(
            string.Join(
                Environment.NewLine,
                string.Empty,
                $"{continued} It ended with IterationLimitReached: Stopped after 25 iterations without completing the task.",
                "The conversation of that run is gone. This is what it left:",
                "Plan:",
                "- [done] Reproduce the bug",
                "- [in progress] Fix the cause",
                "- [pending] Run all tests",
                "Progress notes:",
                "The discount is applied twice.",
                "The fix belongs in OrderCalculator.",
                "Changed files (2): tests/OrderTests.cs, src/OrderCalculator.cs",
                "Tests that failed during the task: Shop.Tests.OrderTests.Discount, Shop.Tests.OrderTests.Tax",
                "Package versions changed: Serilog 3.1.1 -> 4.0.0, Polly 7.0.0 -> 8.2.0",
                "The files may have changed since then: look at the state of the work with git status and read_file before you continue.",
                "The build, test and review results of the earlier run are not kept, so build, test and review again before completion."));
        actual.Should().StartWith("Engineering task of the kind 'bug fix'.");
    }

    [Fact]
    public async Task BuildAsync_Should_SayWhatTheEarlierRunDidNotLeave()
    {
        session.Restore([], string.Empty, [], null, [], [], "It was interrupted before it ended.");

        var actual = await build(new EngineeringTask("Add a README."));

        actual.Should().Be(
            string.Join(
                Environment.NewLine,
                $"{continued} It was interrupted before it ended.",
                "The conversation of that run is gone. This is what it left:",
                "No plan was recorded.",
                "No progress notes were recorded.",
                "No file was changed.",
                "The files may have changed since then: look at the state of the work with git status and read_file before you continue.",
                "The build, test and review results of the earlier run are not kept, so build, test and review again before completion."));
    }

    [Fact]
    public async Task BuildAsync_Should_ShortenLongListsAndALongOutcome()
    {
        var files = Enumerable.Range(1, 33).Select(index => $"src/File{index:00}.cs").ToList();
        var failed = Enumerable.Range(1, 12).Select(index => $"Tests.Test{index:00}").ToList();
        session.Restore([], string.Empty, files, "abc", [new TestRunRecord(1, string.Empty, string.Empty, false, 12, failed)], [], $"It ended with Failed: {new string('x', 700)}");

        var actual = await build(new EngineeringTask("Add a README."));

        actual.Should().Contain($"Changed files (33): {string.Join(", ", files.Take(30))} and 3 more{Environment.NewLine}");
        actual.Should().Contain($"Tests that failed during the task: {string.Join(", ", failed.Take(10))} and 2 more{Environment.NewLine}");
        actual.Should().Contain($"{continued} It ended with Failed: {new string('x', 578)} [...]{Environment.NewLine}");
    }

    [Fact]
    public async Task BuildAsync_Should_Throw_When_TaskIsNull()
    {
        var act = () => new EngineeringContextBuilder(session).BuildAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private Task<string> build(EngineeringTask task) =>
        new EngineeringContextBuilder(session).BuildAsync(task, TestContext.Current.CancellationToken);
}
