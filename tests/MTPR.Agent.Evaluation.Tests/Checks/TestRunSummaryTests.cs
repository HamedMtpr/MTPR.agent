using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Tests.TestDoubles;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class TestRunSummaryTests : EvaluationTest
{
    private string results => PathOf("TestResults");

    [Fact]
    public void Read_Should_AddUpTheResultFilesOfEveryTestProject()
    {
        TestResultFile.Write(results, "first.trx", 3, "Shop.Tests.OrderTests.Total_Should_AddTheTax");
        TestResultFile.Write(Path.Combine(results, "nested"), "second.trx", 4);

        var actual = TestRunSummary.Read(results);

        actual.Should().BeEquivalentTo(new TestRunSummary(8, 7, 1, ["Shop.Tests.OrderTests.Total_Should_AddTheTax"]));
    }

    [Fact]
    public void Read_Should_ReturnNothing_WhenNoTestRan()
    {
        TestRunSummary.Read(results).Should().BeNull("the directory of the results does not exist");

        Directory.CreateDirectory(results);
        File.WriteAllText(Path.Combine(results, "notes.txt"), "no result file");

        TestRunSummary.Read(results).Should().BeNull("no project wrote a result file");

        TestResultFile.Write(results, "empty.trx", 0);

        TestRunSummary.Read(results).Should().BeNull("the only project has no test");
    }

    [Fact]
    public void Read_Should_ReturnNothing_ForAResultFileThatWasCutOff()
    {
        TestResultFile.Write(results, "complete.trx", 2);
        File.WriteAllText(Path.Combine(results, "cut.trx"), "<TestRun><Results><UnitTestResult testName=");

        TestRunSummary.Read(results).Should().BeNull();
    }

    [Fact]
    public void Read_Should_CountWhatAResultFileSays_AlsoWhenPartsOfItAreMissing()
    {
        // A file without counters counts nothing, a counter that is not a number counts as zero, and a failed test can lack its name.
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(results).FullName, "a.trx"), "<TestRun><Results /></TestRun>");
        File.WriteAllText(
            Path.Combine(results, "b.trx"),
            "<TestRun><Results><UnitTestResult outcome=\"Failed\" /></Results><ResultSummary><Counters total=\"2\" passed=\"one\" /></ResultSummary></TestRun>");

        var actual = TestRunSummary.Read(results);

        actual.Should().BeEquivalentTo(new TestRunSummary(2, 0, 0, [string.Empty]));
    }
}
