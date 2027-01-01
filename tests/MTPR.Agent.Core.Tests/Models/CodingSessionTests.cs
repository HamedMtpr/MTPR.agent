using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;
using AwesomeAssertions;

namespace MTPR.Agent.Core.Tests.Models;
public sealed class CodingSessionTests : UnitTest
{
    private static readonly TestIdentity pays = new("tests/bin/Shop.Tests.dll", "Shop.OrderTests.Pays", "Pays", string.Empty);
    private static readonly TestIdentity refunds = new("tests/bin/Shop.Tests.dll", "Shop.OrderTests.Refunds", "Refunds", string.Empty);
    private readonly CodingSession session = new();
    [Fact]
    public void NewSession_Should_HaveNoRunsAndEmptyPlan()
    {
        session.Plan.Should().BeEmpty();
        session.Build.Should().Be(VerificationState.NotRun);
        session.Tests.Should().Be(VerificationState.NotRun);
    }
    [Fact]
    public void RecordBuild_Should_StorePassedOrFailed()
    {
        session.RecordBuild(true);
        session.Build.Should().Be(VerificationState.Passed);
        session.RecordBuild(false);
        session.Build.Should().Be(VerificationState.Failed);
    }
    [Fact]
    public void RecordTests_Should_StorePassedOrFailed()
    {
        session.RecordTests(true, 1);
        session.Tests.Should().Be(VerificationState.Passed);
        session.RecordTests(false, 1);
        session.Tests.Should().Be(VerificationState.Failed);
    }
    [Fact]
    public void RecordChange_Should_ResetBuildAndTests()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1, "T.csproj");
        session.RecordChange();
        session.TestCount.Should().Be(0);
        session.TestTarget.Should().BeEmpty();
        session.BuildTarget.Should().BeEmpty();
        session.Build.Should().Be(VerificationState.NotRun);
        session.Tests.Should().Be(VerificationState.NotRun);
    }
    [Fact]
    public void RecordChange_Should_KeepChangedPaths_When_ResultsAreReset()
    {
        session.RecordChange("a.cs");
        session.RecordChange();
        session.ChangedPaths.Should().Equal("a.cs", string.Empty);
    }
    [Fact]
    public void SetVerifiedEarlier_Should_KeepWhatAnEarlierMessageVerified_AlsoAfterAChange()
    {
        var verified = new Dictionary<string, string> { ["src/A.cs"] = "ABC" };
        session.VerifiedEarlier.Should().BeEmpty();
        session.SetVerifiedEarlier(verified);
        session.RecordChange("src/B.cs");
        session.VerifiedEarlier.Should().BeSameAs(verified);
    }
    [Fact]
    public void SetPlan_Should_ReplacePlan()
    {
        session.SetPlan([new PlanStep("Write code", PlanStepStatus.Done)]);
        session.Plan.Should().ContainSingle().Which.Description.Should().Be("Write code");
    }
    [Fact]
    public void SetPlan_Should_Throw_When_StepsAreNull()
    {
        var act = () => session.SetPlan(null!);
        act.Should().Throw<ArgumentNullException>();
    }
    [Fact]
    public void SetReview_Should_StoreReviewReport()
    {
        var report = new ReviewReport([], "No issues.");
        session.SetReview(report);
        session.Review.Should().BeSameAs(report);
    }
    [Fact]
    public void SetReview_Should_Throw_When_ReportIsNull()
    {
        var act = () => session.SetReview(null!);
        act.Should().Throw<ArgumentNullException>();
    }
    [Fact]
    public void Review_Should_BeNull_Initially()
    {
        session.Review.Should().BeNull();
    }
    [Fact]
    public void RecordChange_Should_InvalidateReview()
    {
        session.SetReview(new ReviewReport([], "Reviewed."));
        session.RecordChange("Program.cs");
        session.Review.Should().BeNull();
    }

    [Fact]
    public void NewSession_Should_BeAGeneralTaskWithoutEvidence()
    {
        session.TaskKind.Should().Be(EngineeringTaskKind.General);
        session.ProgressNotes.Should().BeEmpty();
        session.TestRuns.Should().BeEmpty();
        session.PassedTests.Should().BeEmpty();
        session.PassedIdentities.Should().BeEmpty();
        session.PackageUpgrades.Should().BeEmpty();
        session.PullRequest.Should().BeNull();
    }

    [Fact]
    public void SetTaskKind_Should_StoreTheKind()
    {
        session.SetTaskKind(EngineeringTaskKind.Refactoring);

        session.TaskKind.Should().Be(EngineeringTaskKind.Refactoring);
    }

    [Fact]
    public void SetProgressNotes_Should_ReplaceTheNotes()
    {
        session.SetProgressNotes("first");
        session.SetProgressNotes("second");

        session.ProgressNotes.Should().Be("second");
    }

    [Fact]
    public void SetProgressNotes_Should_Throw_When_NotesAreNull()
    {
        var act = () => session.SetProgressNotes(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void RecordTestRun_Should_KeepEveryRun_AndThePassedTestsOfTheLatestCompleteRun()
    {
        var complete = new TestRunRecord(0, "T.csproj", string.Empty, true, 2, []);
        var filtered = new TestRunRecord(0, "T.csproj", "Name~Pays", false, 1, ["Pays"]);

        session.RecordTestRun(complete, ["Pays", "Refunds"], [pays, refunds]);
        session.RecordTestRun(filtered, ["Refunds"], [refunds]);

        session.TestRuns.Should().Equal(complete, filtered);

        // A filtered run says nothing about the tests that it did not run.
        session.PassedTests.Should().BeEquivalentTo("Pays", "Refunds");
        session.PassedIdentities.Should().BeEquivalentTo([pays, refunds]);
        session.RunsSinceLastChange.Should().Equal(complete);
    }

    [Fact]
    public void RecordTestRun_Should_ReplaceThePassedTests_AlsoWhenTheRunOnlyNamesThem()
    {
        session.RecordTestRun(new TestRunRecord(0, "T.csproj", string.Empty, true, 2, []), ["Pays", "Refunds"], [pays, refunds]);
        session.RecordTestRun(new TestRunRecord(0, "T.csproj", string.Empty, true, 1, []), ["Pays"]);

        // Which test the name stands for is not known, and what an earlier run knew does not say it.
        session.PassedTests.Should().BeEquivalentTo("Pays");
        session.PassedIdentities.Should().BeEmpty();
    }

    [Fact]
    public void RunsSinceLastChange_Should_KeepTheCompleteRunsOfTheCodeAsItIsNow()
    {
        var before = new TestRunRecord(0, "A.csproj", string.Empty, true, 2, []);
        var first = new TestRunRecord(1, "A.csproj", string.Empty, false, 2, ["Pays"]);
        var second = new TestRunRecord(1, "B.csproj", string.Empty, true, 3, []);

        session.RecordTestRun(before, []);
        session.RecordChange("Order.cs");
        session.RecordTestRun(first, []);

        // Another test run replaces the verification results, but both runs describe the same code.
        session.RecordTests(true, 3, "B.csproj");
        session.RecordTestRun(second, []);

        session.RunsSinceLastChange.Should().Equal(first, second);
        session.TestRuns.Should().Equal(before, first, second);
    }

    [Fact]
    public void HasChangedSince_Should_BeTrue_OnlyForARunFromBeforeAChange()
    {
        var first = new TestRunRecord(0, "A.csproj", string.Empty, true, 2, []);
        var second = new TestRunRecord(1, "A.csproj", "Name~Pays", false, 1, ["Pays"]);

        session.RecordTestRun(first, []);
        session.HasChangedSince(first).Should().BeFalse();

        session.RecordChange("Order.cs", "10", "20");
        session.RecordTestRun(second, []);

        session.HasChangedSince(first).Should().BeTrue();
        session.HasChangedSince(second).Should().BeFalse();

        // A command can change something that nobody sees, so the code needs its verification again. No change of the task is known, though.
        session.InvalidateVerification();

        session.RunsSinceLastChange.Should().BeEmpty();
        session.HasChangedSince(second).Should().BeFalse();
    }

    [Fact]
    public void HasChangedSince_Should_CompareTheContent_AndNotCountTheChanges()
    {
        var first = new TestRunRecord(0, string.Empty, "Name~Pays", false, 1, ["Pays"]);
        var second = new TestRunRecord(2, string.Empty, "Name~Pays", false, 1, ["Pays"]);

        session.RecordTestRun(first, []);
        session.RecordChange("Order.cs", "10", "20");
        session.RecordChange("Price.cs", "1", "2");
        session.RecordTestRun(second, []);
        session.RecordChange("Price.cs", "2", "1");

        // One of the two files still has its new content.
        session.HasChangedSince(first).Should().BeTrue();

        session.RecordChange("Order.cs", "20", "30");
        session.RecordChange("Order.cs", "30", "10");

        // Both files are what they were in the first run, and not what they were in the second one.
        session.HasChangedSince(first).Should().BeFalse();
        session.HasChangedSince(second).Should().BeTrue();

        // What the task did is not what it left behind.
        session.ChangedPaths.Should().Equal("Order.cs", "Price.cs", "Price.cs", "Order.cs", "Order.cs");
        session.Tests.Should().Be(VerificationState.NotRun);
    }

    [Theory]
    [InlineData(null, "10")]
    [InlineData("10", null)]
    [InlineData(null, null)]
    public void HasChangedSince_Should_BeTrue_When_AContentIsNotKnown(string? before, string? after)
    {
        var run = new TestRunRecord(0, string.Empty, "Name~Pays", false, 1, ["Pays"]);

        session.RecordTestRun(run, []);
        session.RecordChange("Order.cs", before, after);

        // Nobody can say that the file is the same, so nothing that depends on it is denied.
        session.HasChangedSince(run).Should().BeTrue();
        session.PathsWithNewContent.Should().Equal("Order.cs");
    }

    [Fact]
    public void PathsWithNewContent_Should_NameEveryFileOnce_AndLeaveOutWhatGotItsOldContentBack()
    {
        session.PathsWithNewContent.Should().BeEmpty();

        session.RecordChange("Order.cs", "10", "20");
        session.RecordChange("Price.cs", "1", "2");

        // When the tests ran says nothing about it: the files are compared with what they were before the task.
        session.RecordTestRun(new TestRunRecord(2, string.Empty, string.Empty, true, 2, []), []);
        session.RecordChange("Order.cs", "20", "30");
        session.RecordChange("Price.cs", "2", "1");
        session.RecordChange();

        session.PathsWithNewContent.Should().Equal("Order.cs", string.Empty);
        session.ChangedPaths.Should().Equal("Order.cs", "Price.cs", "Order.cs", "Price.cs", string.Empty);
    }

    [Theory]
    [InlineData(false, "Pays", false)]
    [InlineData(false, null, true)]
    [InlineData(true, null, true)]
    public void RecordTestRun_Should_ForgetThePullRequest_When_ATestFailsInAFilteredRunAfterwards(bool succeeded, string? failedTest, bool isKept)
    {
        var draft = new PullRequestDraft("Title", "Body");
        var review = new ReviewReport([], "No issues.");
        session.RecordTests(true, 2);
        session.SetReview(review);
        session.SetPullRequest(draft);

        session.RecordTestRun(new TestRunRecord(0, string.Empty, "Name~Pays", succeeded, 1, failedTest is null ? [] : [failedTest]), []);

        // The text of the pull request says what the tests showed, and it does not know the failure. The code is the one that was reviewed.
        session.PullRequest.Should().Be(isKept ? draft : null);
        session.Review.Should().BeSameAs(review);
        session.Tests.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public void RecordTestRun_Should_Throw_When_ArgumentIsNull()
    {
        var withoutRun = () => session.RecordTestRun(null!, []);
        var withoutTests = () => session.RecordTestRun(new TestRunRecord(0, string.Empty, string.Empty, true, 1, []), null!);

        withoutRun.Should().Throw<ArgumentNullException>();
        withoutTests.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0, "", true)]
    [InlineData(1, "", false)]
    [InlineData(0, "Name~Pays", false)]
    public void IsBaseline_Should_BeTrue_OnlyForACompleteRunBeforeTheFirstChange(int changesBefore, string filter, bool expected)
    {
        var run = new TestRunRecord(changesBefore, string.Empty, filter, true, 1, []);

        run.IsBaseline.Should().Be(expected);
    }

    [Fact]
    public void RecordChange_Should_ForgetThePassedTestsAndThePullRequest_AndKeepTheEvidence()
    {
        var run = new TestRunRecord(0, string.Empty, string.Empty, true, 1, []);
        session.RecordTestRun(run, ["Pays"], [pays]);
        session.SetPullRequest(new PullRequestDraft("Title", "Body"));
        session.RecordPackageUpgrade(new PackageUpgrade("Serilog", "3.0.0", "4.0.0"));
        session.SetProgressNotes("notes");

        session.RecordChange("Order.cs");

        session.PassedTests.Should().BeEmpty();
        session.PassedIdentities.Should().BeEmpty();
        session.PullRequest.Should().BeNull();
        session.TestRuns.Should().Equal(run);
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.0.0", "4.0.0"));
        session.ProgressNotes.Should().Be("notes");
    }

    [Fact]
    public void RecordTests_Should_ForgetThePassedTestsAndThePullRequest()
    {
        session.RecordTestRun(new TestRunRecord(0, string.Empty, string.Empty, true, 1, []), ["Pays"], [pays]);
        session.SetPullRequest(new PullRequestDraft("Title", "Body"));

        session.RecordTests(true, 1);

        session.PassedTests.Should().BeEmpty();
        session.PassedIdentities.Should().BeEmpty();
        session.PullRequest.Should().BeNull();
    }

    [Fact]
    public void SetPullRequest_Should_StoreTheDraft()
    {
        var draft = new PullRequestDraft("Title", "Body");

        session.SetPullRequest(draft);

        session.PullRequest.Should().BeSameAs(draft);
    }

    [Fact]
    public void SetPullRequest_And_RecordPackageUpgrade_Should_Throw_When_ArgumentIsNull()
    {
        var withoutDraft = () => session.SetPullRequest(null!);
        var withoutUpgrade = () => session.RecordPackageUpgrade(null!);

        withoutDraft.Should().Throw<ArgumentNullException>();
        withoutUpgrade.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Restore_Should_BringBackTheStateOfTheTask_WithoutItsVerification()
    {
        PlanStep[] plan = [new("Write code", PlanStepStatus.Done), new("Write tests", PlanStepStatus.InProgress)];
        var run = new TestRunRecord(0, string.Empty, string.Empty, true, 3, []);
        var upgrade = new PackageUpgrade("Serilog", "3.0.0", "4.0.0");

        session.Restore(plan, "half done", ["src/Order.cs", "tests/OrderTests.cs"], "abc123", [run], [upgrade], "It reached the iteration limit.");

        session.EarlierOutcome.Should().Be("It reached the iteration limit.");
        session.Plan.Should().Equal(plan);
        session.ProgressNotes.Should().Be("half done");
        session.ChangedPaths.Should().Equal("src/Order.cs", "tests/OrderTests.cs");
        session.ReviewBaseCommit.Should().Be("abc123");
        session.TestRuns.Should().Equal(run);
        session.PackageUpgrades.Should().Equal(upgrade);

        // The workspace may have changed since the earlier run, so nothing counts as verified.
        session.Build.Should().Be(VerificationState.NotRun);
        session.Tests.Should().Be(VerificationState.NotRun);
        session.PassedTests.Should().BeEmpty();
        session.PassedIdentities.Should().BeEmpty();
        session.RunsSinceLastChange.Should().BeEmpty();
        session.HasChangedSince(run).Should().BeTrue();

        // What happened between the two runs of the task says nothing about the tests that run from now on.
        var later = new TestRunRecord(2, string.Empty, string.Empty, true, 3, []);
        session.RecordTestRun(later, []);
        session.HasChangedSince(later).Should().BeFalse();
    }

    [Fact]
    public void Restore_Should_LeaveTheBaselineOpen_When_TheEarlierRunMadeNoChange()
    {
        session.Restore([], string.Empty, [], reviewBaseCommit: null, [], [], "It was interrupted.");
        session.SetReviewBaseCommit("def456");

        session.ReviewBaseCommit.Should().Be("def456");
    }

    [Fact]
    public void RecordRefusedCall_Should_KeepACallOnce_AndLeaveTheVerificationAsItIs()
    {
        var first = new RefusedCall("write_file", """{"path":"deploy/version.txt"}""", "The permissions do not allow this call.");
        var second = new RefusedCall("run_command", """{"command":"git push"}""", "The user denied running 'git push'.");

        session.RecordBuild(true);
        session.RecordTests(true, 3);
        session.SetReview(new ReviewReport([], "No issues.", []));
        session.RecordRefusedCall(first);
        session.RecordRefusedCall(second);
        session.RecordRefusedCall(first with { });

        session.RefusedCalls.Should().Equal(first, second);

        // A call that did not run changed nothing, so what was verified still holds.
        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        session.Review.Should().NotBeNull();
    }

    [Fact]
    public void RecordRefusedCall_Should_Throw_When_TheCallIsMissing()
    {
        var act = () => session.RecordRefusedCall(null!);

        act.Should().Throw<ArgumentNullException>();
        session.RefusedCalls.Should().BeEmpty();
    }

    [Fact]
    public void RecordLookup_Should_KeepASearchOnce_WithItsLatestResult_AndLeaveTheVerificationAsItIs()
    {
        var first = new DocumentationLookup("search_documentation", """{"query":"points"}""", "No documentation found.");
        var second = new DocumentationLookup("search_documentation", """{"query":"tiers"}""", "handbook.md:5: Membership");
        var again = first with { Result = "handbook.md:10: Points for an order" };

        session.RecordBuild(true);
        session.SetReview(new ReviewReport([], "No issues.", []));
        session.RecordLookup(first);
        session.RecordLookup(second);
        session.RecordLookup(again);

        // A search that is repeated keeps its place, and the reviewer reads what it returned last.
        session.Lookups.Should().Equal(again, second);

        // Looking something up changes nothing, so what was verified still holds.
        session.Build.Should().Be(VerificationState.Passed);
        session.Review.Should().NotBeNull();
    }

    [Fact]
    public void RecordLookup_Should_Throw_When_TheLookupIsMissing()
    {
        var act = () => session.RecordLookup(null!);

        act.Should().Throw<ArgumentNullException>();
        session.Lookups.Should().BeEmpty();
    }

    [Fact]
    public void EarlierOutcome_Should_BeNull_When_TheTaskStartsNow()
    {
        session.EarlierOutcome.Should().BeNull();
    }

    [Fact]
    public void Restore_Should_Throw_When_ArgumentIsNull()
    {
        var withoutPlan = () => session.Restore(null!, string.Empty, [], null, [], [], "outcome");
        var withoutNotes = () => session.Restore([], null!, [], null, [], [], "outcome");
        var withoutChanges = () => session.Restore([], string.Empty, null!, null, [], [], "outcome");
        var withoutRuns = () => session.Restore([], string.Empty, [], null, null!, [], "outcome");
        var withoutUpgrades = () => session.Restore([], string.Empty, [], null, [], null!, "outcome");
        var withoutOutcome = () => session.Restore([], string.Empty, [], null, [], [], " ");

        withoutPlan.Should().Throw<ArgumentNullException>();
        withoutNotes.Should().Throw<ArgumentNullException>();
        withoutChanges.Should().Throw<ArgumentNullException>();
        withoutRuns.Should().Throw<ArgumentNullException>();
        withoutUpgrades.Should().Throw<ArgumentNullException>();
        withoutOutcome.Should().Throw<ArgumentException>();
    }
}
