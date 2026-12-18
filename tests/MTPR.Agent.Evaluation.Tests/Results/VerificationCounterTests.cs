using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Results;

/// <summary>
/// The rounds of verification of a run, and the model calls that they took: the primary measure of the comparison of <c>verify_change</c>.
/// </summary>
public sealed class VerificationCounterTests : UnitTest
{
    [Fact]
    public void Count_Should_CountTheModelCallsOfARound_OfTheSingleTools()
    {
        // The build and the tests in one answer, and the review in the next one: one round of two model calls.
        var actual = VerificationCounter.Count([call("call-2-1", "build_project"), call("call-2-2", "run_tests"), call("call-3-1", "review_code")]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_CountARoundOfVerifyChange_AsOneModelCall()
    {
        var actual = VerificationCounter.Count(
        [
            call("call-4-1.1", "build_project", parent: "call-4-1"),
            call("call-4-1.2", "run_tests", parent: "call-4-1"),
            call("call-4-1.3", "review_code", parent: "call-4-1"),
            call("call-4-1", "verify_change") with { Composite = true },
        ]);

        actual.Should().Be((1, 1));
    }

    [Fact]
    public void Count_Should_StartARoundAgain_AfterAChange()
    {
        // What was built before the change is gone; a change that was refused or failed changed nothing.
        var actual = VerificationCounter.Count(
        [
            call("call-5-1", "build_project"),
            call("call-6-1", "write_file", access: "Write"),
            call("call-7-1", "run_tests"),
            call("call-7-2", "edit_file", access: "Write", status: ToolCallRecord.Refused),
            call("call-8-1", "edit_file", access: "Write", status: ToolCallRecord.Failed),
            call("call-9-1", "review_code"),
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_LeaveOutAFilteredTestRun_TheCallsOfTheHost_AndARoundWithoutAReview()
    {
        var actual = VerificationCounter.Count(
        [
            call("baseline", "run_tests"),
            call("call-1-1", "build_project"),
            call("call-2-1", "run_tests") with { Filtered = true },
            call("call-3-1", "read_file", access: "Read"),
            call("call-4-1", "review_code"),
            call("step-1", "build_project"),
            call("call-5-1", "build_project"),
            call("call-5-2", "run_tests"),
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_StartEveryRunOfAContinuedTaskWithoutARound()
    {
        // The iterations of a continued run start again at one, and what the earlier run verified is established again.
        var actual = VerificationCounter.Count(
        [
            call("call-1-1", "build_project"),
            call("call-1-1", "run_tests", run: "second"),
            call("call-2-1", "review_code", run: "second"),
        ]);

        actual.Should().Be((1, 2));
    }

    [Fact]
    public void Count_Should_CountNothing_ForARunWithoutCalls() =>
        VerificationCounter.Count([]).Should().Be((0, 0));

    private static ToolCallRecord call(string id, string tool, string access = "Execute", string status = ToolCallRecord.Succeeded, string? parent = null, string run = "first") =>
        new(tool, access, "Allow", status) { Id = id, Run = run, Parent = parent };
}
