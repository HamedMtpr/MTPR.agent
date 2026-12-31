using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringEvidenceTests : UnitTest
{
    private const string noBaseline =
        "No run of every test from before the first change is known, so the task cannot show what worked before. It cannot be completed.";

    private const string notReproduced =
        "The bug was not reproduced: no test failed during the task. Write or find a test that fails because of the bug and run it before the fix.";

    private const string noCause = "The cause of the bug was not recorded. Describe it with record_progress.";

    [Fact]
    public void FindMissing_Should_NeedNothing_When_TaskIsGeneral()
    {
        var actual = EngineeringEvidence.FindMissing(sessionOf(EngineeringTaskKind.General));

        actual.Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_NeedAPlan_When_AFeatureHasNone()
    {
        var actual = EngineeringEvidence.FindMissing(sessionOf(EngineeringTaskKind.Feature));

        actual.Should().Equal("The task has no plan. Record its steps with update_plan and finish them.");
    }

    [Fact]
    public void FindMissing_Should_NameTheUnfinishedSteps_When_APlanIsNotDone()
    {
        var session = sessionOf(EngineeringTaskKind.Feature);
        session.SetPlan(
        [
            new("Add the model", PlanStepStatus.Done),
            new("Add the service", PlanStepStatus.InProgress),
            new("Add the tests", PlanStepStatus.Pending)
        ]);

        var actual = EngineeringEvidence.FindMissing(session);

        actual.Should().Equal(
            "The plan has 2 unfinished step(s): 'Add the service', 'Add the tests'. Finish them, or remove a step that is no longer needed with update_plan.");
    }

    [Fact]
    public void FindMissing_Should_NameTheFirstUnfinishedSteps_AndCountTheRest_When_ThereAreMany()
    {
        var session = sessionOf(EngineeringTaskKind.Feature);
        session.SetPlan([.. Enumerable.Range(1, 7).Select(number => new PlanStep($"Step {number}", PlanStepStatus.Pending))]);

        var actual = EngineeringEvidence.FindMissing(session);

        actual.Should().ContainSingle().Which.Should().Contain("7 unfinished step(s): 'Step 1', 'Step 2', 'Step 3', 'Step 4', 'Step 5' and 2 more.");
    }

    [Fact]
    public void FindMissing_Should_NeedNothing_When_EveryStepOfAFeatureIsDone()
    {
        var session = sessionOf(EngineeringTaskKind.Feature);
        session.SetPlan([new("Add the model", PlanStepStatus.Done)]);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Theory]
    [InlineData(EngineeringTaskKind.Refactoring)]
    [InlineData(EngineeringTaskKind.Migration)]
    [InlineData(EngineeringTaskKind.DependencyUpgrade)]
    [InlineData(EngineeringTaskKind.TestGeneration)]
    public void FindMissing_Should_NeedABaseline_When_NoCompleteRunFromBeforeTheFirstChangeIsKnown(EngineeringTaskKind kind)
    {
        var session = sessionOf(kind);

        // Neither a filtered run nor a run after a change shows what worked before.
        session.RecordTestRun(run(changesBefore: 0, succeeded: true, count: 1, filter: "Name~Pays"), []);
        session.RecordTestRun(run(changesBefore: 1, succeeded: true, count: 5), []);

        EngineeringEvidence.FindMissing(session).Should().Contain(noBaseline);
        EngineeringEvidence.BaselineOf(session).Should().BeNull();
    }

    [Fact]
    public void FindMissing_Should_RejectABaselineThatFailed()
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: false, count: 5, failed: ["Pays", "Ships"]), []);

        var actual = EngineeringEvidence.FindMissing(session);

        actual.Should().Equal(
            "The tests failed before the first change (2 failed test(s) are known), so the task cannot show that it kept what worked. It cannot be completed.");
    }

    [Theory]
    [InlineData(EngineeringTaskKind.Refactoring)]
    [InlineData(EngineeringTaskKind.TestGeneration)]
    public void FindMissing_Should_NeedARunOfTheBaselineTests_When_TheyDidNotRunSinceTheLastChange(EngineeringTaskKind kind)
    {
        var session = sessionOf(kind);
        session.RecordTestRun(run(0, succeeded: true, count: 5), []);
        session.RecordChange("src/Order.cs");

        // A filtered run compares with nothing, and a run from before the last change does not describe the code as it is now.
        session.RecordTestRun(run(1, succeeded: true, count: 1, filter: "Name~Pays"), []);

        EngineeringEvidence.FindMissing(session).Should().Equal(
            "The baseline of the task ran the tests of the whole workspace, and they did not run since the last change."
            + " Run them with run_tests, so that the task can show what it kept working.");
    }

    [Fact]
    public void FindMissing_Should_NeedARunOfTheBaselineTests_When_OnlyOtherTestsRanSinceTheLastChange()
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: true, count: 5, target: "Shop.slnx"), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(run(1, succeeded: true, count: 3, target: "tests/Shop.Tests/Shop.Tests.csproj"), []);

        EngineeringEvidence.FindMissing(session).Should().Equal(
            "The baseline of the task ran the tests of 'Shop.slnx', and they did not run since the last change."
            + " Run them with run_tests, so that the task can show what it kept working.");
    }

    [Fact]
    public void FindMissing_Should_CompareTheBaseline_WithTheLastRunOfTheSameTests()
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: true, count: 5, target: "Shop.slnx"), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(run(1, succeeded: true, count: 4, target: "Shop.slnx"), []);
        session.RecordTestRun(run(1, succeeded: true, count: 5, target: "Shop.slnx"), []);

        // A later run of another target, which the other criteria can ask for, does not replace the comparison.
        session.RecordTestRun(run(1, succeeded: true, count: 3, target: "tests/Shop.Tests/Shop.Tests.csproj"), []);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Theory]
    [InlineData("tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData("./tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData(@"tests\Shop.Tests\Shop.Tests.csproj")]
    [InlineData("tests/Shop.Tests//Shop.Tests.csproj")]
    [InlineData("tests/Other/../Shop.Tests/Shop.Tests.csproj")]
    public void FindMissing_Should_RecognizeTheTargetOfTheBaseline_HoweverItIsWritten(string target)
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: true, count: 5, target: "tests/Shop.Tests/Shop.Tests.csproj"), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(run(1, succeeded: true, count: 5, target: target), []);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_TakeAnotherCaseForAnotherTarget_WhenNoWorkspaceIsKnown()
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: true, count: 5, target: "tests/Shop.Tests/Shop.Tests.csproj"), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(run(1, succeeded: true, count: 5, target: "TESTS/shop.tests/Shop.Tests.csproj"), []);

        // Only the file system knows whether the two are one file. Without it nothing says so, and evidence is not guessed.
        EngineeringEvidence.FindMissing(session).Should().ContainSingle().Which.Should().StartWith(
            "The baseline of the task ran the tests of 'tests/Shop.Tests/Shop.Tests.csproj', and they did not run since the last change.");
    }

    [Fact]
    public void FindMissing_Should_RejectTestsThatPassedBeforeTheFirstChangeAndFailNow()
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: true, count: 5, target: "Shop.slnx"), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(run(1, succeeded: false, count: 5, target: "Shop.slnx", failed: ["Pays"]), []);

        EngineeringEvidence.FindMissing(session).Should().Equal(
            "The baseline of the task ran the tests of 'Shop.slnx'. They passed before the first change and fail now: fix what the task broke.");
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    public void FindMissing_Should_RejectLostTests_When_ARefactoringRunsFewerTestsThanTheBaseline(int testsNow, bool expected)
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(run(0, succeeded: true, count: 5), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(run(1, succeeded: true, count: testsNow), []);

        var actual = EngineeringEvidence.FindMissing(session);

        actual.Should().HaveCount(expected ? 1 : 0);

        if (expected)
        {
            actual[0].Should().Be(
                "The last run of the tests of the whole workspace executed 4 test(s), but 5 ran before the first change."
                + " No test may be lost: restore the missing tests.");
        }
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void FindMissing_Should_NeedMoreTestsThanTheBaseline_When_TestsAreGenerated(int testsNow, bool expected)
    {
        var session = sessionOf(EngineeringTaskKind.TestGeneration);
        session.RecordTestRun(run(0, succeeded: true, count: 5), []);
        session.RecordChange("tests/OrderTests.cs");
        session.RecordTestRun(run(1, succeeded: true, count: testsNow), []);

        var actual = EngineeringEvidence.FindMissing(session);

        actual.Should().HaveCount(expected ? 1 : 0);

        if (expected)
        {
            actual[0].Should().Be(
                $"The last run of the tests of the whole workspace executed {testsNow} test(s) and 5 ran before the first change. The task must add tests.");
        }
    }

    [Fact]
    public void FindMissing_Should_NeedNewTests_When_TestGenerationChangedNothingYet()
    {
        var session = sessionOf(EngineeringTaskKind.TestGeneration);
        session.RecordTestRun(run(0, succeeded: true, count: 5), []);

        // The baseline itself is the last run of the tests, so nothing was added.
        EngineeringEvidence.FindMissing(session).Should().ContainSingle().Which.Should().EndWith("The task must add tests.");
    }

    [Fact]
    public void FindMissing_Should_NeedAPlanAndABaseline_When_AMigrationHasNeither()
    {
        var actual = EngineeringEvidence.FindMissing(sessionOf(EngineeringTaskKind.Migration));

        actual.Should().Equal("The task has no plan. Record its steps with update_plan and finish them.", noBaseline);
    }

    [Fact]
    public void FindMissing_Should_NeedARecordedUpgrade_When_DependenciesAreUpgraded()
    {
        var session = sessionOf(EngineeringTaskKind.DependencyUpgrade);
        session.RecordTestRun(run(0, succeeded: true, count: 5), []);

        var before = EngineeringEvidence.FindMissing(session);
        session.RecordPackageUpgrade(new PackageUpgrade("Serilog", "3.0.0", "4.0.0"));
        var after = EngineeringEvidence.FindMissing(session);

        before.Should().Equal("No package version was changed. Change it with update_package, so that the upgrade is recorded.");
        after.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EngineeringTaskKind.BugFix)]
    [InlineData(EngineeringTaskKind.RegressionFix)]
    public void FindMissing_Should_NeedAReproductionAndACause_When_NoTestFailedDuringTheTask(EngineeringTaskKind kind)
    {
        var session = sessionOf(kind);
        session.RecordTestRun(run(0, succeeded: true, count: 5), ["Pays"]);

        EngineeringEvidence.FindMissing(session).Should().Equal(notReproduced, noCause);
    }

    [Fact]
    public void FindMissing_Should_WaitForThePassingRun_When_TheBugWasReproduced()
    {
        var session = reproduced();

        // The other criteria ask for the passing run; the evidence adds nothing until then.
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_AcceptTheFix_When_AFailedTestPassesInTheLastRun()
    {
        var session = reproduced();
        session.RecordChange("src/Order.cs");
        session.RecordTests(true, 6);
        session.RecordTestRun(run(2, succeeded: true, count: 6), ["Pays", "Refunds", "Ships"]);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().Equal("Refunds");
    }

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_NoFailedTestPassesInTheLastRun()
    {
        var session = reproduced();
        session.RecordChange("src/Order.cs");
        session.RecordTests(true, 5);
        session.RecordTestRun(run(2, succeeded: true, count: 5), ["Pays", "Ships"]);

        var actual = EngineeringEvidence.FindMissing(session);

        // The reproducing test was removed instead of being made to pass.
        actual.Should().Equal(
            "None of the tests that failed during the task passes in the last test run: Refunds, Cancels. The fix must make the reproducing test pass, and the test must stay.");
    }

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_TheLastRunDoesNotNameItsTests()
    {
        var session = reproduced();
        session.RecordChange("src/Order.cs");
        session.RecordTests(true, 6);
        session.RecordTestRun(run(2, succeeded: true, count: 6), []);

        var actual = EngineeringEvidence.FindMissing(session);

        actual.Should().Equal("The last test run did not report the names of its tests, so it cannot be shown that a failing test passes now.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void FindMissing_Should_NeedTheCause_When_TheBugWasReproducedWithoutRecordingIt(string notes)
    {
        var session = reproduced();
        session.SetProgressNotes(notes);

        EngineeringEvidence.FindMissing(session).Should().Equal(noCause);
    }

    [Theory]
    [InlineData(EngineeringTaskKind.General, false)]
    [InlineData(EngineeringTaskKind.Feature, false)]
    [InlineData(EngineeringTaskKind.BugFix, false)]
    [InlineData(EngineeringTaskKind.RegressionFix, false)]
    [InlineData(EngineeringTaskKind.Refactoring, true)]
    [InlineData(EngineeringTaskKind.Migration, true)]
    [InlineData(EngineeringTaskKind.DependencyUpgrade, true)]
    [InlineData(EngineeringTaskKind.TestGeneration, true)]
    public void NeedsBaseline_Should_BeTrue_ForTheKindsThatMustKeepWhatWorked(EngineeringTaskKind kind, bool expected)
    {
        EngineeringEvidence.NeedsBaseline(kind).Should().Be(expected);
    }

    [Fact]
    public void BaselineOf_Should_ReturnTheFirstCompleteRunFromBeforeTheFirstChange()
    {
        var session = sessionOf(EngineeringTaskKind.Refactoring);
        var filtered = run(0, succeeded: false, count: 1, filter: "Name~Pays");
        var first = run(0, succeeded: true, count: 5);
        var second = run(0, succeeded: true, count: 6);
        session.RecordTestRun(filtered, []);
        session.RecordTestRun(first, []);
        session.RecordTestRun(second, []);

        EngineeringEvidence.BaselineOf(session).Should().BeSameAs(first);
    }

    // A bug fix whose test failed twice under two names, with its cause recorded.
    private static CodingSession reproduced()
    {
        var session = sessionOf(EngineeringTaskKind.BugFix);

        session.RecordChange("tests/OrderTests.cs");
        session.RecordTestRun(run(1, succeeded: false, count: 6, filter: "Name~Refunds", failed: ["Refunds"]), []);
        session.RecordTestRun(run(1, succeeded: false, count: 6, failed: ["Refunds", "Cancels"]), ["Pays"]);
        session.SetProgressNotes("The refund is rounded before the tax is added.");

        return session;
    }

    private static CodingSession sessionOf(EngineeringTaskKind kind)
    {
        var session = new CodingSession();

        session.SetTaskKind(kind);

        return session;
    }

    private static TestRunRecord run(int changesBefore, bool succeeded, int count, string filter = "", string[]? failed = null, string target = "") =>
        new(changesBefore, target, filter, succeeded, count, failed ?? []);
}
