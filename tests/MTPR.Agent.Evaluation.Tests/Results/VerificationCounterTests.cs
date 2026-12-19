using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Results;

/// <summary>
/// The rounds of verification of a run, and the model calls that they took: the primary measure of the comparison of <c>verify_change</c>.
/// A round counts when its review followed a build that passed and a run of every test that passed.
/// </summary>
public sealed class VerificationCounterTests : UnitTest
{
    private const string build = "build_project";
    private const string tests = "run_tests";
    private const string review = "review_code";

    [Fact]
    public void Count_Should_CountTheModelCallsOfARound_OfTheSingleTools()
    {
        // The build and the tests in one answer, and the review in the next one: one round of two model calls.
        var actual = VerificationCounter.Count([call("call-2-1", build), call("call-2-2", tests), call("call-3-1", review)]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_CountARoundOfVerifyChange_AsOneModelCall()
    {
        var actual = VerificationCounter.Count(
        [
            call("call-4-1.1", build, parent: "call-4-1"),
            call("call-4-1.2", tests, parent: "call-4-1"),
            call("call-4-1.3", review, parent: "call-4-1"),
            call("call-4-1", "verify_change") with { Composite = true },
        ]);

        actual.Should().Be((1, 1));
    }

    [Fact]
    public void Count_Should_CountAVerifyChangeThatStoppedBeforeItsReview_InTheRoundOfTheNextOne()
    {
        // The first verification stopped at its test run, which failed, and reviewed nothing. Without a change, the second one ends the round.
        var actual = VerificationCounter.Count(
        [
            call("call-4-1.1", build, parent: "call-4-1"),
            call("call-4-1.2", tests, status: ToolCallRecord.Failed, parent: "call-4-1"),
            call("call-4-1", "verify_change", status: ToolCallRecord.Failed) with { Composite = true },
            call("call-5-1.1", build, parent: "call-5-1"),
            call("call-5-1.2", tests, parent: "call-5-1"),
            call("call-5-1.3", review, parent: "call-5-1"),
            call("call-5-1", "verify_change") with { Composite = true },
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_StartARoundAgain_AfterAChange()
    {
        // What was built and tested before the change is gone; a change that was refused or failed changed nothing.
        var actual = VerificationCounter.Count(
        [
            call("call-5-1", build),
            call("call-5-2", tests),
            call("call-6-1", "write_file", access: "Write"),
            call("call-7-1", build),
            call("call-7-2", tests),
            call("call-7-3", "edit_file", access: "Write", status: ToolCallRecord.Refused),
            call("call-8-1", "edit_file", access: "Write", status: ToolCallRecord.Failed),
            call("call-9-1", review),
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_NotCountAReview_ThatDidNotFollowABuildAndARunOfEveryTest()
    {
        // A review after a test run without a build, after a build without a test run, and after a build and a filtered test run.
        VerificationCounter.Count([call("call-1-1", tests), call("call-2-1", review)]).Should().Be((0, 0));
        VerificationCounter.Count([call("call-1-1", build), call("call-2-1", review)]).Should().Be((0, 0));
        VerificationCounter.Count([call("call-1-1", build), call("call-1-2", tests) with { Filtered = true }, call("call-2-1", review)]).Should().Be((0, 0));

        // A review by itself: the first review of a run, a review that is repeated, and a review after a change.
        VerificationCounter.Count([call("call-1-1", review)]).Should().Be((0, 0));
        VerificationCounter.Count([call("call-1-1", build), call("call-1-2", tests), call("call-2-1", review), call("call-3-1", review)]).Should().Be((1, 2));
        VerificationCounter.Count(
        [
            call("call-1-1", build),
            call("call-1-2", tests),
            call("call-2-1", review),
            call("call-3-1", "edit_file", access: "Write"),
            call("call-4-1", review),
        ]).Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_CountTheRoundThatBuiltTestedAndReviewed_AndNotTheOneBeforeItThatDidNotBuild()
    {
        // As a model does that reviews after its tests, is told that the build is missing, and then builds, tests and reviews.
        var actual = VerificationCounter.Count(
        [
            call("call-6-1", tests),
            call("call-8-1", review),
            call("call-10-1", build),
            call("call-12-1", tests),
            call("call-14-1", review),
        ]);

        actual.Should().Be((1, 3));
    }

    [Fact]
    public void Count_Should_NotCountARound_WhoseLatestBuildOrTestRunDidNotPass()
    {
        VerificationCounter.Count([call("call-1-1", build, status: ToolCallRecord.Failed), call("call-1-2", tests), call("call-2-1", review)]).Should().Be((0, 0));
        VerificationCounter.Count([call("call-1-1", build), call("call-1-2", tests, status: ToolCallRecord.Failed), call("call-2-1", review)]).Should().Be((0, 0));

        // The latest of them decides, as it does for the completion of a task.
        VerificationCounter.Count(
        [
            call("call-1-1", build),
            call("call-1-2", tests),
            call("call-2-1", tests, status: ToolCallRecord.Failed),
            call("call-3-1", review),
        ]).Should().Be((0, 0));

        // A build that failed and passed when it was tried again is a part of its round, with its model call.
        VerificationCounter.Count(
        [
            call("call-1-1", build, status: ToolCallRecord.Failed),
            call("call-2-1", build),
            call("call-2-2", tests),
            call("call-3-1", review),
        ]).Should().Be((1, 3));
    }

    [Fact]
    public void Count_Should_LeaveOutACallThatWasRefused_AndGoOnAfterAReviewThatFailed()
    {
        // A call that was refused ran nothing: it is no build, no test run and no review, and its model call is none of the round.
        VerificationCounter.Count(
        [
            call("call-1-1", build, status: ToolCallRecord.Refused),
            call("call-2-1", build),
            call("call-2-2", tests),
            call("call-3-1", review, status: ToolCallRecord.Refused),
            call("call-4-1", review),
        ]).Should().Be((1, 2));
        VerificationCounter.Count([call("call-1-1", build), call("call-1-2", tests, status: ToolCallRecord.Refused), call("call-2-1", review)]).Should().Be((0, 0));

        // A review that failed left no report, so the round ends with the review that succeeded, and holds the model calls of both.
        VerificationCounter.Count(
        [
            call("call-1-1", build),
            call("call-1-2", tests),
            call("call-2-1", review, status: ToolCallRecord.Failed),
            call("call-3-1", review),
        ]).Should().Be((1, 3));
    }

    [Fact]
    public void Count_Should_LeaveOutAFilteredTestRun_TheCallsOfTheHost_AndARoundWithoutAReview()
    {
        var actual = VerificationCounter.Count(
        [
            call("baseline", tests),
            call("call-1-1", build),
            call("call-1-2", tests),
            call("call-2-1", tests) with { Filtered = true },
            call("call-3-1", "read_file", access: "Read"),
            call("call-4-1", review),
            call("step-1", build),
            call("step-2", tests),
            call("call-5-1", build),
            call("call-5-2", tests),
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_StartEveryRunOfAContinuedTaskWithoutARound()
    {
        // The iterations of a continued run start again at one, and what the earlier run built and tested is established again.
        var actual = VerificationCounter.Count(
        [
            call("call-1-1", build),
            call("call-1-2", tests),
            call("call-1-1", review, run: "second"),
            call("call-2-1", build, run: "second"),
            call("call-2-2", tests, run: "second"),
            call("call-3-1", review, run: "second"),
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_CountNothing_ForARunWithoutCalls() =>
        VerificationCounter.Count([]).Should().Be((0, 0));

    private static ToolCallRecord call(string id, string tool, string access = "Execute", string status = ToolCallRecord.Succeeded, string? parent = null, string run = "first") =>
        new(tool, access, "Allow", status) { Id = id, Run = run, Parent = parent };
}
