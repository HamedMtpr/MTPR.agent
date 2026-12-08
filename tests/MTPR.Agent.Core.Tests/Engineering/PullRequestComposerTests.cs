using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class PullRequestComposerTests : UnitTest
{
    private static readonly PullRequestFacts noFacts = new("main", [], [], string.Empty, 0);

    private readonly CodingSession session = new();

    [Fact]
    public void Compose_Should_DescribeTheTaskItsChangesAndItsEvidence()
    {
        session.SetTaskKind(EngineeringTaskKind.BugFix);
        session.SetTaskRequirements("  Orders with a discount get the wrong total.  ");
        session.SetPlan([new("Reproduce the bug", PlanStepStatus.Done), new("Fix the cause", PlanStepStatus.Done), new("Tidy up", PlanStepStatus.Pending)]);
        session.SetProgressNotes("The discount was applied twice in OrderCalculator.Total.");
        session.RecordTestRun(new TestRunRecord(0, string.Empty, string.Empty, true, 12, []), []);
        session.RecordTestRun(new TestRunRecord(1, string.Empty, "FullyQualifiedName~Discount", false, 1, ["Shop.Tests.OrderTests.Discount"]), []);
        session.RecordPackageUpgrade(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
        session.RecordBuild(true);
        session.RecordTests(true, 13);
        session.RecordTestRun(new TestRunRecord(2, string.Empty, string.Empty, true, 13, []), ["Shop.Tests.OrderTests.Discount", "Shop.Tests.OrderTests.Total"]);
        session.SetReview(new ReviewReport([new ReviewIssue(ReviewSeverity.Warning, ReviewCategory.CodeQuality, "A long method.")], "Fine."));
        var facts = new PullRequestFacts(
            "fix/discount",
            ["2222222 fix(orders): apply the discount once", "1111111 test(orders): reproduce the wrong total"],
            [("src/Shop/OrderCalculator.cs", "modified"), ("tests/Shop.Tests/OrderTests.cs", "added")],
            "2 files changed, 14 insertions(+), 3 deletions(-)",
            UncommittedFiles: 1);

        var actual = PullRequestComposer.Compose("fix(orders): apply the discount once", "The discount is applied once.", session, facts);

        actual.Title.Should().Be("fix(orders): apply the discount once");
        actual.Body.ReplaceLineEndings("\n").Should().Be(
            """
            ## Summary

            The discount is applied once.

            ## Task

            Bug fix: Orders with a discount get the wrong total.

            ## Changes

            Branch `fix/discount`, 2 commit(s) since the start of the task. 2 files changed, 14 insertions(+), 3 deletions(-).

            - `src/Shop/OrderCalculator.cs` (modified)
            - `tests/Shop.Tests/OrderTests.cs` (added)

            ### Commits

            - 2222222 fix(orders): apply the discount once
            - 1111111 test(orders): reproduce the wrong total

            ## Plan

            - [x] Reproduce the bug
            - [x] Fix the cause
            - [ ] Tidy up

            ## Verification

            - Build: passed
            - Tests: passed, 13 executed
            - Baseline: 12 test(s) passed before the first change
            - Failed during the task and pass now: `Shop.Tests.OrderTests.Discount`
            - Package upgrades: Serilog 3.1.1 → 4.0.0
            - Code review: no blocking issue, 1 warning(s) and note(s)

            ## Notes

            The discount was applied twice in OrderCalculator.Total.

            > **Not committed:** 1 file(s) have changes that are not committed. Commit them before the pull request is opened.
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Compose_Should_LeaveOutWhatTheTaskDoesNotHave()
    {
        session.SetTaskRequirements("Add a README.");

        var actual = PullRequestComposer.Compose("docs: add a README", "Adds the README.", session, noFacts);

        actual.Body.ReplaceLineEndings("\n").Should().Be(
            """
            ## Summary

            Adds the README.

            ## Task

            Add a README.

            ## Changes

            Branch `main`, 0 commit(s) since the start of the task.

            ## Verification

            - Build: not run since the last change
            - Tests: not run since the last change, 0 executed
            - Code review: not performed for the current changes
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Compose_Should_ReportAFailedBuildAndFailedTests()
    {
        session.SetTaskRequirements("Add a README.");
        session.RecordBuild(false);
        session.RecordTests(false, 4);

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().Contain("- Build: failed").And.Contain("- Tests: failed, 4 executed");
    }

    [Fact]
    public void Compose_Should_NotReportABaseline_When_TheTestsFailedBeforeTheFirstChange()
    {
        session.SetTaskRequirements("Add a README.");
        session.RecordTestRun(new TestRunRecord(0, string.Empty, string.Empty, false, 12, ["Shop.Tests.OrderTests.Total"]), []);

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().NotContain("Baseline");
    }

    [Fact]
    public void Compose_Should_ReportAReviewThatIsIncomplete()
    {
        session.SetTaskRequirements("Add a README.");
        session.SetReview(new ReviewReport([], "Incomplete.", ["Coverage is missing.", "The diff is too large."]));

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().EndWith("- Code review: incomplete, 2 reason(s)");
    }

    [Fact]
    public void Compose_Should_ReportTheBlockingIssuesOfAReview()
    {
        session.SetTaskRequirements("Add a README.");
        session.SetReview(new ReviewReport(
            [
                new ReviewIssue(ReviewSeverity.Error, ReviewCategory.CodeQuality, "A defect."),
                new ReviewIssue(ReviewSeverity.Error, ReviewCategory.CodeQuality, "Another defect."),
                new ReviewIssue(ReviewSeverity.Info, ReviewCategory.CodeQuality, "A note.")
            ],
            "Blocked.",
            []));

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().EndWith("- Code review: 2 blocking issue(s), 1 warning(s) and note(s)");
    }

    [Fact]
    public void Compose_Should_ReportACleanReview()
    {
        session.SetTaskRequirements("Add a README.");
        session.SetReview(new ReviewReport([], "Clean."));

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().EndWith("- Code review: no blocking issue");
    }

    [Fact]
    public void Compose_Should_ShortenLongLists()
    {
        var failed = Enumerable.Range(1, 12).Select(index => $"Tests.Test{index:00}").ToList();
        session.SetTaskRequirements(new string('x', 1_600));
        session.RecordTestRun(new TestRunRecord(1, string.Empty, string.Empty, false, 12, failed), []);
        session.RecordTestRun(new TestRunRecord(2, string.Empty, string.Empty, true, 12, []), failed);
        var facts = noFacts with { Files = [.. Enumerable.Range(1, 53).Select(index => ($"src/File{index:00}.cs", "modified"))] };

        var actual = PullRequestComposer.Compose("title", "summary", session, facts);

        actual.Body.Should().Contain($"{new string('x', 1_500)} [...]{Environment.NewLine}");
        actual.Body.Should().Contain($"- `src/File50.cs` (modified){Environment.NewLine}- and 3 more files{Environment.NewLine}");
        actual.Body.Should().Contain($"- Failed during the task and pass now: {string.Join(", ", failed.Take(10).Select(test => $"`{test}`"))} and 2 more{Environment.NewLine}");
    }
}
