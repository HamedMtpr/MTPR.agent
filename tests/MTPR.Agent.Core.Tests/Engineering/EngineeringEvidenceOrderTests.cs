using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;
using static MTPR.Agent.Core.Tests.Engineering.EngineeringTestData;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// Test runs prove a fix in one order only: a test fails, the task changes something, and the same test passes in a run of every test.
/// </summary>
public sealed class EngineeringEvidenceOrderTests : UnitTest
{
    private static readonly TestIdentity pays = TestOf("Shop.OrderTests.Pays");
    private static readonly TestIdentity refunds = TestOf("Shop.OrderTests.Refunds");
    private static readonly TestIdentity ships = TestOf("Shop.OrderTests.Ships");

    private readonly CodingSession session = new();

    public EngineeringEvidenceOrderTests()
    {
        session.SetTaskKind(EngineeringTaskKind.BugFix);
        session.SetProgressNotes("The refund is rounded before the tax is added.");
    }

    [Fact]
    public void FixedTests_Should_NotCountAPass_When_TheTestFailedAfterTheLastFullRun()
    {
        PassEveryTest(session, pays, refunds);
        fail(refunds);

        EngineeringEvidence.FixedTests(session).Should().BeEmpty();

        // The run of every test stays what it is. Only the conclusion from it was wrong.
        session.PassedIdentities.Should().BeEquivalentTo([pays, refunds]);
        session.Tests.Should().Be(VerificationState.Passed);
    }

    [Theory]
    [InlineData(EngineeringTaskKind.BugFix)]
    [InlineData(EngineeringTaskKind.RegressionFix)]
    public void FindMissing_Should_RejectTheFix_When_TheReproductionFollowsTheLastFullRun(EngineeringTaskKind kind)
    {
        session.SetTaskKind(kind);
        PassEveryTest(session, pays, refunds);
        fail(refunds);

        EngineeringEvidence.FindMissing(session).Should().Equal(failedAfterwards("Shop.OrderTests.Refunds"));
    }

    [Fact]
    public void FixedTests_Should_ForgetAFix_When_TheSameTestFailsAgain()
    {
        fail(refunds);
        PassEveryTest(session, pays, refunds);

        EngineeringEvidence.FixedTests(session).Should().Equal(refunds);
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();

        fail(refunds);

        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
        EngineeringEvidence.FindMissing(session).Should().Equal(failedAfterwards("Shop.OrderTests.Refunds"));
    }

    [Fact]
    public void FixedTests_Should_AcceptTheFix_When_AFullRunPassesAfterTheLatestFailure()
    {
        PassEveryTest(session, pays, refunds);
        fail(refunds);
        PassEveryTest(session, pays, refunds);

        EngineeringEvidence.FixedTests(session).Should().Equal(refunds);
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Fact]
    public void FixedTests_Should_WaitForAFullRun_When_AFilteredRunPassesAfterTheFailure()
    {
        PassEveryTest(session, pays, refunds);
        fail(refunds);
        pass(refunds);

        // The filtered run shows that the test can pass, and not that it passes together with all the others.
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
        EngineeringEvidence.FindMissing(session).Should().Equal(failedAfterwards("Shop.OrderTests.Refunds"));

        PassEveryTest(session, pays, refunds);

        EngineeringEvidence.FixedTests(session).Should().Equal(refunds);
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Fact]
    public void FixedTests_Should_CompareTheOrderOfRuns_ForEachTestIdentity()
    {
        // Two rows of a theory have one name, and each of them is a test of its own.
        var first = refunds with { Case = "1" };
        var second = refunds with { Case = "2" };
        fail(first, second);
        PassEveryTest(session, first, second);
        fail(first);

        EngineeringEvidence.FixedTests(session).Should().Equal(second);
    }

    [Fact]
    public void FixedTests_Should_DoubtEveryTestOfAName_When_ALaterRunKnowsItsFailureByNameAlone()
    {
        var first = refunds with { Case = "1" };
        var second = refunds with { Case = "2" };
        fail(first, second, pays);
        PassEveryTest(session, first, second, pays);
        session.RecordTestRun(FailedRun(1, "Name~Refunds", first) with { FailedIdentities = [] }, []);

        // Nothing says which of the two failed, so neither of them is known to pass now.
        EngineeringEvidence.FixedTests(session).Should().Equal(pays);
        EngineeringEvidence.FindMissing(session).Should().Equal(failedAfterwards("Shop.OrderTests.Refunds"));
    }

    [Fact]
    public void FindMissing_Should_NeedARunOfEveryTest_When_AnotherTestFailsAfterTheFix()
    {
        fail(refunds);
        PassEveryTest(session, pays, refunds);
        fail(pays);

        // The bug is fixed as far as the tests know, and still the last thing that was seen is a failure.
        EngineeringEvidence.FixedTests(session).Should().Equal(refunds);
        EngineeringEvidence.FindMissing(session).Should().Equal(failedAfterwards("Shop.OrderTests.Pays"));

        RunEveryTest(session, pays, refunds);

        // One of the tests passes because of a change, and that is enough. The other one failed once and proves nothing.
        EngineeringEvidence.FixedTests(session).Should().Equal(refunds);
        EngineeringEvidence.UnstableTests(session).Should().Equal(pays);
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void FindMissing_Should_KeepTheFix_When_ALaterFilteredRunNamesNoFailedTest(bool succeeded, int count)
    {
        fail(refunds);
        PassEveryTest(session, pays, refunds);
        session.RecordTestRun(new(1, string.Empty, "Name~Refunds", succeeded, count, []), []);

        // The filter chose a test that passes, or it matches none. Neither says anything against the run of every test.
        EngineeringEvidence.FixedTests(session).Should().Equal(refunds);
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_NothingChangedBetweenTheFailureAndTheSuccess()
    {
        session.RecordChange("tests/OrderTests.cs");
        fail(refunds);
        RunEveryTest(session, pays, refunds);

        // The runs stand in the right order, and still nothing was fixed.
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
        EngineeringEvidence.UnstableTests(session).Should().Equal(refunds);
        EngineeringEvidence.FindMissing(session).Should().Equal(bothWithTheSameCode("Shop.OrderTests.Refunds"));
    }

    [Fact]
    public void FindMissing_Should_RejectTheFix_When_OnlyACommandWithoutAChangeCameBetween()
    {
        fail(refunds);
        session.InvalidateVerification();
        RunEveryTest(session, pays, refunds);

        EngineeringEvidence.FindMissing(session).Should().Equal(bothWithTheSameCode("Shop.OrderTests.Refunds"));
    }

    [Fact]
    public void FindMissing_Should_RejectAFix_WithWhichTheTestFailedAgain()
    {
        fail(pays, refunds);
        PassEveryTest(session, pays, refunds);
        fail(pays, refunds);
        RunEveryTest(session, pays, refunds);

        // The tests fail alone and pass among the others. The change that is there did not end that.
        EngineeringEvidence.FindMissing(session).Should().Equal(bothWithTheSameCode("Shop.OrderTests.Pays, Shop.OrderTests.Refunds"));
    }

    [Fact]
    public void FindMissing_Should_AcceptTheFix_When_ItWasTakenOutAndPutBack()
    {
        // The fix was written first, so the new test never failed.
        PassEveryTest(session, pays, refunds);
        session.RecordChange("src/Order.cs");
        fail(refunds);
        PassEveryTest(session, pays, refunds);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_NameTheFirstLaterFailures_AndCountTheRest_When_ThereAreMany()
    {
        var tests = Enumerable.Range(1, 7).Select(number => TestOf($"Test{number}")).ToArray();
        PassEveryTest(session, tests);
        fail(tests);

        EngineeringEvidence.FindMissing(session).Should().Equal(failedAfterwards("Test1, Test2, Test3, Test4, Test5 and 2 more"));
    }

    [Fact]
    public void LaterFailures_Should_NameEveryTestOnce_ThatFailedAfterTheLastFullRun()
    {
        fail(refunds);
        PassEveryTest(session, pays, refunds, ships);
        fail(ships);
        pass(ships);
        fail(pays, ships);

        EngineeringEvidence.LaterFailures(session).Should().Equal("Shop.OrderTests.Ships", "Shop.OrderTests.Pays");
    }

    [Fact]
    public void LaterFailures_Should_BeEmpty_When_ThereIsNoSuccessToDoubt()
    {
        // No run of every test is known.
        fail(pays);
        EngineeringEvidence.LaterFailures(session).Should().BeEmpty();

        // The code has changed since.
        RunEveryTest(session, pays);
        fail(pays);
        session.RecordChange("src/Order.cs");
        EngineeringEvidence.LaterFailures(session).Should().BeEmpty();

        // The run of every test failed itself.
        session.RecordTests(false, 1);
        session.RecordTestRun(FailedRun(1, string.Empty, pays), []);
        fail(pays);
        EngineeringEvidence.LaterFailures(session).Should().BeEmpty();
    }

    private static string failedAfterwards(string names) =>
        $"The last run of every test passed, but a later run with a filter failed: {names}."
        + " A success before a failure does not prove that the bug is fixed."
        + " Fix the cause of the failure and run every test again, without a filter.";

    private static string bothWithTheSameCode(string names) =>
        $"These tests failed during the task and pass now, both with the same code: {names}."
        + " A file that was written with the same content, or that got its old content back, did not change."
        + " So no fix made them pass, and their result depends on something else, such as the order of the tests or a state that another test leaves behind."
        + " Fix the cause and run every test again."
        + " If the fix was there before they failed, show what it does:"
        + " take it out, run the test so that it fails, put it back, and run every test.";

    // Runs of the tests that a filter chose.
    private void fail(params TestIdentity[] tests) =>
        session.RecordTestRun(FailedRun(session.ChangedPaths.Count, "Name~Order", tests), []);

    private void pass(params TestIdentity[] tests) =>
        session.RecordTestRun(
            new(session.ChangedPaths.Count, string.Empty, "Name~Order", true, tests.Length, []),
            tests.Select(test => test.Name),
            tests);
}
