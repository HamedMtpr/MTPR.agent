using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Parsers;

public sealed class TrxTestOutcomeReaderTests : WorkspaceTestBase
{
    private const string assembly = "tests/bin/Debug/net10.0/Shop.Tests.dll";
    private const string method = "Shop.OrderTests.Refunds";

    // The runner shows no more than fifty characters of an argument.
    private const string cutName = "Shop.OrderTests.Refunds(reason: \"The parcel arrived on the day after the one that was p\"\u00B7\u00B7\u00B7)";

    [Fact]
    public void Read_Should_ReturnThePassedAndTheFailedTests()
    {
        writeResults(
            "run.trx",
            ("OrderTests.Pays", "Passed"),
            ("OrderTests.Refunds", "Failed"),
            ("OrderTests.Ships", "NotExecuted"),
            ("OrderTests.Cancels(reason: \"late\")", "Passed"));

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.Passed.Should().Equal("OrderTests.Pays", "OrderTests.Cancels(reason: \"late\")");
        actual.Failed.Should().Equal("OrderTests.Refunds");
    }

    [Fact]
    public void Read_Should_KeepDifferentTests_When_TheyHaveTheSameDisplayName()
    {
        writeTests("run.trx", testOf(cutName, "Failed", "first"), testOf(cutName, "Passed", "second"), testOf(cutName, "Failed", "third"));

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.Passed.Should().Equal(cutName);
        actual.Failed.Should().Equal(cutName, cutName);
        actual.PassedIdentities.Should().Equal(new TestIdentity(assembly, method, cutName, "second"));
        actual.FailedIdentities.Should().Equal(new TestIdentity(assembly, method, cutName, "first"), new TestIdentity(assembly, method, cutName, "third"));
    }

    [Fact]
    public void Read_Should_TellTheTestsOfTwoAssembliesApart()
    {
        // The tests of one project run once for every target framework, each time from an assembly of its own.
        const string other = "tests/bin/Debug/net9.0/Shop.Tests.dll";
        writeTests("a.trx", testOf(method, "Passed", "id"));
        writeTests("b.trx", testOf(method, "Failed", "id") with { Assembly = PathOf(other) });

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.PassedIdentities.Should().Equal(new TestIdentity(assembly, method, method, string.Empty));
        actual.FailedIdentities.Should().Equal(new TestIdentity(other, method, method, string.Empty));
    }

    [Theory]
    [InlineData("Failed", "Failed")]
    [InlineData("Failed", "Passed")]
    [InlineData("Passed", "Passed")]
    [InlineData("Passed", "NotExecuted")]
    public void Read_Should_IdentifyNoTest_When_TheRunDoesNotTellTwoResultsApart(string first, string second)
    {
        // Two rows that a theory found while it ran, with arguments that are shown alike.
        const string name = "Shop.OrderTests.Refunds(order: Order { })";
        writeTests(
            "run.trx",
            testOf(name, first, "id") with { DefinedName = method },
            testOf(name, second, "id") with { DefinedName = method },
            testOf("Shop.OrderTests.Pays", "Passed", "other") with { MethodName = "Pays" });

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        (actual!.Passed.Count + actual.Failed.Count).Should().Be(second == "NotExecuted" ? 2 : 3);
        actual.FailedIdentities.Should().BeEmpty();
        actual.PassedIdentities.Should().Equal(new TestIdentity(assembly, "Shop.OrderTests.Pays", "Shop.OrderTests.Pays", string.Empty));
    }

    [Fact]
    public void Read_Should_IdentifyNoTest_When_TheFileOnlyNamesItsTests()
    {
        writeResults("run.trx", ("OrderTests.Pays", "Passed"), ("OrderTests.Refunds", "Failed"));

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.PassedIdentities.Should().BeEmpty();
        actual.FailedIdentities.Should().BeEmpty();
    }

    [Fact]
    public void Read_Should_JoinTheResultFilesOfSeveralTestProjects_InTheOrderOfTheirNames()
    {
        writeResults("b.trx", ("B.Passes", "Passed"), ("B.Fails", "Failed"));
        writeResults("a.trx", ("A.Passes", "Passed"));

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.Passed.Should().Equal("A.Passes", "B.Passes");
        actual.Failed.Should().Equal("B.Fails");
    }

    [Fact]
    public void Read_Should_SkipResultsWithoutAName()
    {
        File.WriteAllText(
            PathOf("run.trx"),
            """<TestRun xmlns="urn:trx"><Results><UnitTestResult outcome="Passed" /><UnitTestResult testName="" outcome="Failed" /></Results></TestRun>""");

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.Passed.Should().BeEmpty();
        actual.Failed.Should().BeEmpty();
    }

    [Fact]
    public void Read_Should_SkipAFileThatIsNoXml_AndReadTheOthers()
    {
        File.WriteAllText(PathOf("broken.trx"), "<TestRun");
        writeResults("run.trx", ("A.Passes", "Passed"));

        var actual = TrxTestOutcomeReader.Read(Root, Root);

        actual!.Passed.Should().Equal("A.Passes");
    }

    [Fact]
    public void Read_Should_ReturnNull_When_NoFileCanBeRead()
    {
        File.WriteAllText(PathOf("broken.trx"), "<TestRun");

        TrxTestOutcomeReader.Read(Root, Root).Should().BeNull();
    }

    [Fact]
    public void Read_Should_ReturnNull_When_DirectoryHasNoResultFile()
    {
        File.WriteAllText(PathOf("coverage.xml"), "<coverage />");
        Directory.CreateDirectory(PathOf("nested"));
        File.WriteAllText(PathOf("nested/run.trx"), "<TestRun />");

        TrxTestOutcomeReader.Read(Root, Root).Should().BeNull();
    }

    [Fact]
    public void Read_Should_ReturnNull_When_DirectoryDoesNotExist()
    {
        TrxTestOutcomeReader.Read(PathOf("missing"), Root).Should().BeNull();
    }

    private DefinedTest testOf(string name, string outcome, string id) => new(name, outcome, id) { Assembly = PathOf(assembly) };

    private void writeResults(string name, params (string Name, string Outcome)[] results) =>
        File.WriteAllText(PathOf(name), TestResultFiles.Create(results));

    private void writeTests(string name, params DefinedTest[] tests) =>
        File.WriteAllText(PathOf(name), TestResultFiles.CreateWithDefinitions(tests));
}
