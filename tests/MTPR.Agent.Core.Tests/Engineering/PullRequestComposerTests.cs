using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;
using static MTPR.Agent.Core.Tests.Engineering.EngineeringTestData;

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
        session.RecordTestRun(FailedRun(1, "FullyQualifiedName~Discount", TestOf("Shop.Tests.OrderTests.Discount")), []);
        session.RecordChange("src/Shop/OrderCalculator.cs");
        session.RecordPackageUpgrade(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
        session.RecordBuild(true);
        session.RecordTests(true, 13);
        passNow(TestOf("Shop.Tests.OrderTests.Discount"), TestOf("Shop.Tests.OrderTests.Total"));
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
    public void Compose_Should_NotReportAnotherTestWithTheSameName_AsFixed()
    {
        const string name = "Shop.Tests.OrderTests.Refunds(reason: \"The parcel arrived two weeks after the day that wa\"\u00B7\u00B7\u00B7)";
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTestRun(FailedRun(1, string.Empty, TestOf(name, "1"), TestOf("Shop.Tests.OrderTests.Total")), []);
        session.RecordChange("src/Order.cs");
        passNow(TestOf(name, "2"), TestOf("Shop.Tests.OrderTests.Total"));

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        // The case that failed is not among the tests of the last run, although one of them has its name.
        actual.Body.Should().Contain($"- Failed during the task and pass now: `Shop.Tests.OrderTests.Total`{Environment.NewLine}");
        actual.Body.Should().NotContain("Refunds");
    }

    [Fact]
    public void Compose_Should_NotNameFixedTests_When_OnlyOthersOfTheSameNamePass()
    {
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTestRun(FailedRun(1, string.Empty, TestOf("Refunds", "1")), []);
        session.RecordChange("src/Order.cs");
        passNow(TestOf("Refunds", "2"));

        PullRequestComposer.Compose("title", "summary", session, noFacts).Body.Should().NotContain("pass now");
    }

    [Fact]
    public void Compose_Should_NotReportATestAsFixed_When_ItFailedAfterTheLastFullRun()
    {
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTestRun(FailedRun(1, "Name~Order", TestOf("Refunds"), TestOf("Total")), []);
        session.RecordChange("src/Order.cs");
        session.RecordTests(true, 3);
        passNow(TestOf("Refunds"), TestOf("Ships"), TestOf("Total"));
        session.RecordTestRun(FailedRun(2, "Name~Order", TestOf("Refunds"), TestOf("Ships")), []);

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        // The run of every test passed, and the reader has to know that it was not the last one.
        actual.Body.ReplaceLineEndings("\n").Should().Contain(
            "- Tests: passed, 3 executed\n- Failed after that run: `Refunds`, `Ships`\n- Failed during the task and pass now: `Total`\n- Code review:");
    }

    [Fact]
    public void Compose_Should_NameWhatFailedInOtherRunsOfTheSameCode()
    {
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTestRun(FailedRun(1, string.Empty, TestOf("Refunds"), TestOf("Total")) with { Target = "tests/Shop.Tests.csproj" }, []);
        session.RecordTestRun(new TestRunRecord(1, "tests/Bank.Tests.csproj", string.Empty, false, 3, []), []);
        session.RecordTestRun(new TestRunRecord(1, string.Empty, string.Empty, false, 3, []), []);
        session.RecordTests(true, 2, "tests/Stock.Tests.csproj");
        session.RecordTestRun(
            new TestRunRecord(1, "tests/Stock.Tests.csproj", string.Empty, true, 2, []),
            ["Ships", "Total"],
            [TestOf("Ships"), TestOf("Total")]);

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        // The tests passed in the project that was tested last, and the reader has to know what the other runs said.
        actual.Body.ReplaceLineEndings("\n").Should().Contain(
            "- Tests: passed, 2 executed\n"
            + "- Failed in another run with the same code: `Refunds`, the tests of `tests/Bank.Tests.csproj`, the tests of the whole workspace\n"
            + "- Failed and passed with the same code: `Total`\n- Code review:");
    }

    [Fact]
    public void Compose_Should_TellATestThatWasFixed_FromOneThatPassesWithTheCodeOfItsFailure()
    {
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTestRun(FailedRun(1, "Name~Refunds", TestOf("Refunds")), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(FailedRun(2, string.Empty, TestOf("Ships")), []);
        session.RecordTests(true, 3);
        passNow(TestOf("Refunds"), TestOf("Ships"), TestOf("Total"));

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        // Nothing was done about the second test, so its result can be another one the next time.
        actual.Body.ReplaceLineEndings("\n").Should().Contain(
            "- Tests: passed, 3 executed\n"
            + "- Failed during the task and pass now: `Refunds`\n"
            + "- Failed and passed with the same code: `Ships`\n- Code review:");
    }

    [Fact]
    public void Compose_Should_NotNameAnUpgrade_ThatWasTakenBack()
    {
        const string packages = "Directory.Packages.props";
        session.SetTaskRequirements("Upgrade Serilog.");
        session.RecordPackageUpgrade(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
        session.RecordChange(packages, "3.1.1", "4.0.0");

        PullRequestComposer.Compose("title", "summary", session, noFacts).Body.Should()
            .Contain($"- Package upgrades: Serilog 3.1.1 → 4.0.0{Environment.NewLine}");

        session.RecordPackageUpgrade(new PackageUpgrade("Serilog", "4.0.0", "3.1.1"));
        session.RecordChange(packages, "4.0.0", "3.1.1");

        PullRequestComposer.Compose("title", "summary", session, noFacts).Body.Should().NotContain("Package upgrades");
    }

    [Fact]
    public void Compose_Should_NameTheTestsOfOneNameOnce_WithTheirNumber()
    {
        TestIdentity[] tests = [TestOf("Refunds", "1"), TestOf("Total"), TestOf("Refunds", "2")];
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTestRun(FailedRun(1, string.Empty, tests), []);
        session.RecordChange("src/Order.cs");
        passNow(tests);

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().Contain($"- Failed during the task and pass now: `Refunds` (2 tests), `Total`{Environment.NewLine}");
    }

    [Fact]
    public void Compose_Should_ShortenLongLists()
    {
        var failed = Enumerable.Range(1, 12).Select(index => TestOf($"Tests.Test{index:00}")).ToArray();
        session.SetTaskRequirements(new string('x', 1_600));
        session.RecordTestRun(FailedRun(1, string.Empty, failed), []);
        session.RecordChange("src/Order.cs");
        passNow(failed);
        var facts = noFacts with { Files = [.. Enumerable.Range(1, 53).Select(index => ($"src/File{index:00}.cs", "modified"))] };

        var actual = PullRequestComposer.Compose("title", "summary", session, facts);

        actual.Body.Should().Contain($"{new string('x', 1_500)} [...]{Environment.NewLine}");
        actual.Body.Should().Contain($"- `src/File50.cs` (modified){Environment.NewLine}- and 3 more files{Environment.NewLine}");
        actual.Body.Should().Contain($"- Failed during the task and pass now: {string.Join(", ", failed.Take(10).Select(test => $"`{test.Name}`"))} and 2 more{Environment.NewLine}");
    }

    [Fact]
    public void Compose_Should_ShortenTheListOfLaterFailures()
    {
        var tests = Enumerable.Range(1, 12).Select(index => TestOf($"Tests.Test{index:00}")).ToArray();
        session.SetTaskRequirements("A refund is paid twice.");
        session.RecordTests(true, 12);
        passNow(tests);
        session.RecordTestRun(FailedRun(2, "Name~Order", tests), []);

        var actual = PullRequestComposer.Compose("title", "summary", session, noFacts);

        actual.Body.Should().Contain($"- Failed after that run: {string.Join(", ", tests.Take(10).Select(test => $"`{test.Name}`"))} and 2 more{Environment.NewLine}");
        actual.Body.Should().NotContain("pass now");
    }

    // The latest run of every test, in which each of them passed.
    private void passNow(params TestIdentity[] tests) =>
        session.RecordTestRun(new TestRunRecord(2, string.Empty, string.Empty, true, tests.Length, []), tests.Select(test => test.Name), tests);
}
