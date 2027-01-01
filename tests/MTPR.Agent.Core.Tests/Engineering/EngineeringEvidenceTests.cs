using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;
using static MTPR.Agent.Core.Tests.Engineering.EngineeringTestData;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringEvidenceTests : UnitTest
{
    private const string noBaseline =
        "No run of every test from before the first change is known, so the task cannot show what worked before. It cannot be completed.";

    private const string notReproduced =
        "The bug was not reproduced: no test failed during the task. Write or find a test that fails because of the bug and run it before the fix.";

    private const string noCause = "The cause of the bug was not recorded. Describe it with record_progress.";

    private const string noUpgrade =
        "No package version was changed with update_package, so no upgrade is recorded. Change the version with this tool. A version that it cannot change has to be written in plain text first, and a version that another tool changed has to get its old value back first.";

    // The test runner cuts a long argument off, so every row of the theory that starts like this has one name.
    private const string cutOff = "Shop.OrderTests.Refunds(reason: \"The parcel arrived two weeks after the day that wa\"\u00B7\u00B7\u00B7)";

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

        before.Should().Equal(noUpgrade);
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
        PassEveryTest(session, TestOf("Pays"), TestOf("Refunds"), TestOf("Ships"));

        // One of the two tests that failed is enough, and the one that failed in two runs is one test.
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().Equal(TestOf("Refunds"));
    }

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_NoFailedTestPassesInTheLastRun()
    {
        var session = reproduced();
        PassEveryTest(session, TestOf("Pays"), TestOf("Ships"));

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

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_AnotherTestWithTheSameNamePasses()
    {
        // An author can give the tests of two classes one name.
        var failed = new TestIdentity("tests/Shop.Tests/bin/Debug/net10.0/Shop.Tests.dll", "Shop.OrderTests.Refunds", "A refund is paid once", "1");
        var other = failed with { Method = "Shop.InvoiceTests.Refunds", Case = "2" };
        var session = reproducedWith(failed);
        PassEveryTest(session, other);

        EngineeringEvidence.FindMissing(session).Should().Equal(notIdentified("A refund is paid once"));
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
    }

    [Theory]
    [InlineData("tests/Shop.Tests/bin/Release/net10.0/Shop.Tests.dll")]
    [InlineData("tests/Shop.Tests/bin/Debug/net9.0/Shop.Tests.dll")]
    [InlineData("tests/Store.Tests/bin/Debug/net10.0/Shop.Tests.dll")]
    public void FindMissing_Should_RejectTheFix_When_TheTestPassesInAnotherAssembly(string assembly)
    {
        var failed = TestOf("Shop.OrderTests.Refunds");
        var session = reproducedWith(failed);
        PassEveryTest(session, failed with { Assembly = assembly });

        EngineeringEvidence.FindMissing(session).Should().Equal(notIdentified("Shop.OrderTests.Refunds"));
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_AcceptTheFix_When_TheSameTestCasePasses()
    {
        var failed = TestOf(cutOff, "1");
        var session = reproducedWith(failed);

        // The session of a task that was continued compares with what a checkpoint kept, which is never the same object.
        PassEveryTest(session, TestOf(cutOff, "2"), TestOf(cutOff, "1"));

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().Equal(failed);
    }

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_TheReproducingTestCaseWasRemoved()
    {
        var session = reproducedWith(TestOf(cutOff, "1"), TestOf("Shop.OrderTests.Cancels"));

        // Before the change, both rows ran and one of them failed. Now the other one is left, and it always passed.
        PassEveryTest(session, TestOf(cutOff, "2"), TestOf("Shop.OrderTests.Pays"));

        // Of the two tests that failed, only the one whose name is still there can be mistaken.
        EngineeringEvidence.FindMissing(session).Should().Equal(notIdentified(cutOff));
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_RecognizeTheSameTest_AfterAFilteredReproduction()
    {
        var failed = TestOf(cutOff, "1");
        var session = reproducedWith(failed);
        session.RecordChange("src/Order.cs");

        // The filter helps to see that the test passes, and it proves nothing: the other tests did not run.
        session.RecordTestRun(run(2, succeeded: true, count: 1, filter: "Name~Refunds"), [failed.Name], [failed]);

        EngineeringEvidence.FixedTests(session).Should().BeEmpty();

        // The run of every test can have another target than the run that reproduced the bug.
        session.RecordTests(true, 2, "Shop.slnx");
        session.RecordTestRun(run(2, succeeded: true, count: 2, target: "Shop.slnx"), [failed.Name, "Pays"], [failed, TestOf("Pays")]);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().Equal(failed);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void FindMissing_Should_RejectTheFix_When_OneOfTheRunsKnowsItsTestsByNameAlone(bool failedIsIdentified, bool passedIsIdentified)
    {
        var test = TestOf("Shop.OrderTests.Refunds");
        var failing = FailedRun(1, string.Empty, test);
        var session = sessionOf(EngineeringTaskKind.BugFix);
        session.SetProgressNotes("The refund is rounded before the tax is added.");
        session.RecordTestRun(failedIsIdentified ? failing : failing with { FailedIdentities = [] }, []);
        session.RecordChange("src/Order.cs");
        session.RecordTests(true, 1);
        session.RecordTestRun(run(2, succeeded: true, count: 1), [test.Name], passedIsIdentified ? [test] : []);

        // The name may stand for the same test, and nothing shows it.
        EngineeringEvidence.FindMissing(session).Should().Equal(notIdentified("Shop.OrderTests.Refunds"));
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_NameTheFirstTestsThatCannotBeIdentified_AndCountTheRest_When_ThereAreMany()
    {
        var failed = Enumerable.Range(1, 7).Select(number => TestOf($"Test{number}", "1")).ToArray();
        var session = reproducedWith(failed);
        PassEveryTest(session, [.. failed.Select(test => test with { Case = "2" })]);

        EngineeringEvidence.FindMissing(session).Should().Equal(notIdentified("Test1, Test2, Test3, Test4, Test5 and 2 more"));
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

    private static string notIdentified(string names) =>
        "No test that failed during the task can be identified in the last test run."
        + $" A test of the same name passes, but nothing shows that it is the one that failed: {names}."
        + " Put a test case back that was changed or removed."
        + " If none was, reproduce the bug again: run the test without the fix, so that it fails, and then run every test with the fix,"
        + " both times with the same target."
        + " A test method without arguments can always be told from the others.";

    // A bug fix with its cause recorded, for which one test failed in two runs and another test in one of them.
    private static CodingSession reproduced()
    {
        var session = reproducedWith(TestOf("Refunds"));

        session.RecordTestRun(FailedRun(1, string.Empty, TestOf("Refunds"), TestOf("Cancels")), ["Pays"], [TestOf("Pays")]);

        return session;
    }

    private static CodingSession reproducedWith(params TestIdentity[] failed)
    {
        var session = sessionOf(EngineeringTaskKind.BugFix);

        session.RecordChange("tests/OrderTests.cs");
        session.RecordTestRun(FailedRun(1, "Name~Refunds", failed), []);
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
