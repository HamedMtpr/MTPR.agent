using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Parsers;

public sealed class TrxTestOutcomeReaderTests : WorkspaceTestBase
{
    [Fact]
    public void Read_Should_ReturnThePassedAndTheFailedTests()
    {
        writeResults(
            "run.trx",
            ("OrderTests.Pays", "Passed"),
            ("OrderTests.Refunds", "Failed"),
            ("OrderTests.Ships", "NotExecuted"),
            ("OrderTests.Cancels(reason: \"late\")", "Passed"));

        var actual = TrxTestOutcomeReader.Read(Root);

        actual!.Passed.Should().Equal("OrderTests.Pays", "OrderTests.Cancels(reason: \"late\")");
        actual.Failed.Should().Equal("OrderTests.Refunds");
    }

    [Fact]
    public void Read_Should_JoinTheResultFilesOfSeveralTestProjects_InTheOrderOfTheirNames()
    {
        writeResults("b.trx", ("B.Passes", "Passed"), ("B.Fails", "Failed"));
        writeResults("a.trx", ("A.Passes", "Passed"));

        var actual = TrxTestOutcomeReader.Read(Root);

        actual!.Passed.Should().Equal("A.Passes", "B.Passes");
        actual.Failed.Should().Equal("B.Fails");
    }

    [Fact]
    public void Read_Should_SkipResultsWithoutAName()
    {
        File.WriteAllText(
            PathOf("run.trx"),
            """<TestRun xmlns="urn:trx"><Results><UnitTestResult outcome="Passed" /><UnitTestResult testName="" outcome="Failed" /></Results></TestRun>""");

        var actual = TrxTestOutcomeReader.Read(Root);

        actual!.Passed.Should().BeEmpty();
        actual.Failed.Should().BeEmpty();
    }

    [Fact]
    public void Read_Should_SkipAFileThatIsNoXml_AndReadTheOthers()
    {
        File.WriteAllText(PathOf("broken.trx"), "<TestRun");
        writeResults("run.trx", ("A.Passes", "Passed"));

        var actual = TrxTestOutcomeReader.Read(Root);

        actual!.Passed.Should().Equal("A.Passes");
    }

    [Fact]
    public void Read_Should_ReturnNull_When_NoFileCanBeRead()
    {
        File.WriteAllText(PathOf("broken.trx"), "<TestRun");

        TrxTestOutcomeReader.Read(Root).Should().BeNull();
    }

    [Fact]
    public void Read_Should_ReturnNull_When_DirectoryHasNoResultFile()
    {
        File.WriteAllText(PathOf("coverage.xml"), "<coverage />");
        Directory.CreateDirectory(PathOf("nested"));
        File.WriteAllText(PathOf("nested/run.trx"), "<TestRun />");

        TrxTestOutcomeReader.Read(Root).Should().BeNull();
    }

    [Fact]
    public void Read_Should_ReturnNull_When_DirectoryDoesNotExist()
    {
        TrxTestOutcomeReader.Read(PathOf("missing")).Should().BeNull();
    }

    private void writeResults(string name, params (string Name, string Outcome)[] results) =>
        File.WriteAllText(PathOf(name), TestResultFiles.Create(results));
}
