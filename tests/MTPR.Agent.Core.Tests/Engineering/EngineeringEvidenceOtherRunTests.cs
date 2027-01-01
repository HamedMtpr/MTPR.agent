using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;
using static MTPR.Agent.Core.Tests.Engineering.EngineeringTestData;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// The latest run of every test decides whether the tests pass, and it can have tested another project than the run that failed.
/// </summary>
public sealed class EngineeringEvidenceOtherRunTests : UnitTest
{
    private const string shop = "tests/Shop.Tests.csproj";
    private const string bank = "tests/Bank.Tests.csproj";

    private static readonly TestIdentity pays = TestOf("Shop.OrderTests.Pays");
    private static readonly TestIdentity refunds = TestOf("Shop.OrderTests.Refunds");
    private static readonly TestIdentity books = TestOf("Bank.AccountTests.Books");

    private readonly CodingSession session = new();

    [Theory]
    [InlineData("")]
    [InlineData("Name~Refunds")]
    public void OtherFailures_Should_NameTheTest_When_AnotherProjectPassesWithTheSameCode(string filter)
    {
        session.RecordChange("src/Order.cs", "10", "20");
        fail(shop, filter, pays, refunds);
        fail(shop, "Name~Order", refunds);
        pass(bank, string.Empty, books);

        // The task can be completed with the second run, so the reader of its pull request has to know of the first one.
        testsOf(session).Should().Equal("Shop.OrderTests.Pays", "Shop.OrderTests.Refunds");
        targetsOf(session).Should().BeEmpty();
    }

    [Fact]
    public void OtherFailures_Should_BeEmpty_When_TheTestsAreNotKnownToPass()
    {
        fail(shop, string.Empty, refunds);
        testsOf(session).Should().BeEmpty();

        pass(bank, string.Empty, books);
        testsOf(session).Should().Equal("Shop.OrderTests.Refunds");

        // The results say nothing about the code any more, and the next run says what is true then.
        session.InvalidateVerification();
        testsOf(session).Should().BeEmpty();

        // A command that changed no file leaves the code as it is.
        pass(bank, string.Empty, books);
        testsOf(session).Should().Equal("Shop.OrderTests.Refunds");
    }

    [Fact]
    public void OtherFailures_Should_LeaveOutWhatFailedWithOtherCode()
    {
        fail(shop, string.Empty, refunds);
        session.RecordChange("src/Order.cs", "10", "20");
        pass(bank, string.Empty, books);

        testsOf(session).Should().BeEmpty();

        session.RecordChange("src/Order.cs", "20", "10");
        pass(bank, string.Empty, books);

        // The change was taken back, so the code is the one with which the test failed.
        testsOf(session).Should().Equal("Shop.OrderTests.Refunds");
    }

    [Theory]
    [InlineData(shop, "", false)]
    [InlineData(shop, "Name~Order", false)]
    [InlineData(shop, "Name~Refunds", true)]
    [InlineData(bank, "", true)]
    public void OtherFailures_Should_LeaveOutARun_When_TheSameTestsRanAgain(string target, string filter, bool isNamed)
    {
        fail(shop, "Name~Order", refunds);
        pass(target, filter, pays);
        pass(bank, string.Empty, books);

        testsOf(session).Should().HaveCount(isNamed ? 1 : 0);
    }

    [Fact]
    public void OtherFailures_Should_LeaveOutATest_When_TheLatestRunKnowsThatItPasses()
    {
        var first = refunds with { Case = "1" };
        var second = refunds with { Case = "2" };
        fail(shop, string.Empty, pays, first, second);

        // The solution has both projects. One of the two tests of one name is gone, and the other one does not stand for it.
        pass("Shop.slnx", string.Empty, pays, first, books);

        testsOf(session).Should().Equal("Shop.OrderTests.Refunds");

        pass("Shop.slnx", string.Empty, pays, first, second, books);

        testsOf(session).Should().BeEmpty();
    }

    [Fact]
    public void OtherFailures_Should_NameATest_When_OnlyItsNameIsKnown()
    {
        session.RecordTestRun(FailedRun(0, string.Empty, refunds) with { Target = shop, FailedIdentities = [] }, []);
        pass("Shop.slnx", string.Empty, refunds);

        // A test of that name passes, and nothing says that it is the one that failed.
        testsOf(session).Should().Equal("Shop.OrderTests.Refunds");
    }

    [Fact]
    public void OtherFailures_Should_LeaveOutWhatFailedAfterTheLatestRun()
    {
        fail(shop, string.Empty, pays, refunds);
        pass(bank, string.Empty, books);
        fail(shop, "Name~Refunds", refunds);

        EngineeringEvidence.LaterFailures(session).Should().Equal("Shop.OrderTests.Refunds");
        testsOf(session).Should().Equal("Shop.OrderTests.Pays");
    }

    [Theory]
    [InlineData("", 3, true)]
    [InlineData("", 0, false)]
    [InlineData("Name~Order", 3, false)]
    public void OtherFailures_Should_NameTheTarget_When_ARunOfEveryTestFailsWithoutNamingOne(string filter, int count, bool isNamed)
    {
        // The process of the tests can end before it reports them. A target without a test did not fail, and a filtered run says nothing about its target.
        session.RecordTestRun(new(0, shop, filter, Succeeded: false, count, []), []);
        session.RecordTestRun(new(0, shop, filter, Succeeded: false, count, []), []);
        pass(bank, string.Empty, books);

        targetsOf(session).Should().HaveCount(isNamed ? 1 : 0).And.BeSubsetOf([shop]);
        testsOf(session).Should().BeEmpty();
    }

    [Fact]
    public void OtherFailures_Should_KeepTheNames_When_TheNextRunNamesNoTest()
    {
        fail(shop, string.Empty, refunds);
        session.RecordTestRun(new(0, shop, string.Empty, Succeeded: false, TestCount: 2, []), []);
        pass(bank, string.Empty, books);

        testsOf(session).Should().Equal("Shop.OrderTests.Refunds");
        targetsOf(session).Should().Equal(shop);
    }

    private static IReadOnlyList<string> testsOf(CodingSession session) => EngineeringEvidence.OtherFailures(session).Tests;

    private static IReadOnlyList<string> targetsOf(CodingSession session) => EngineeringEvidence.OtherFailures(session).Targets;

    private void fail(string target, string filter, params TestIdentity[] tests)
    {
        if (filter.Length == 0)
        {
            session.RecordTests(false, tests.Length, target);
        }

        session.RecordTestRun(FailedRun(session.ChangedPaths.Count, filter, tests) with { Target = target }, []);
    }

    private void pass(string target, string filter, params TestIdentity[] tests)
    {
        if (filter.Length == 0)
        {
            session.RecordTests(true, tests.Length, target);
        }

        session.RecordTestRun(
            new(session.ChangedPaths.Count, target, filter, Succeeded: true, tests.Length, []),
            tests.Select(test => test.Name),
            tests);
    }
}
