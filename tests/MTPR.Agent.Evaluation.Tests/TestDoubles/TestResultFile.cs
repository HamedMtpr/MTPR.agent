using System.Globalization;
using System.Text;

namespace MTPR.Agent.Evaluation.Tests.TestDoubles;

/// <summary>
/// Writes result files as the test runner of the .NET SDK writes them.
/// </summary>
internal static class TestResultFile
{
    /// <summary>
    /// Writes the result file of a test run.
    /// </summary>
    /// <param name="directory">The directory of the results.</param>
    /// <param name="name">The name of the file.</param>
    /// <param name="passed">The number of tests that passed.</param>
    /// <param name="failed">The names of the tests that failed.</param>
    public static void Write(string directory, string name, int passed, params string[] failed)
    {
        var builder = new StringBuilder()
            .Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n")
            .Append("<TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\">\n  <Results>\n");

        for (var number = 1; number <= passed; number++)
        {
            builder.Append(CultureInfo.InvariantCulture, $"    <UnitTestResult testName=\"Passes{number}\" outcome=\"Passed\" />\n");
        }

        foreach (var test in failed)
        {
            builder.Append(CultureInfo.InvariantCulture, $"    <UnitTestResult testName=\"{test}\" outcome=\"Failed\" />\n");
        }

        builder
            .Append("  </Results>\n  <ResultSummary>\n")
            .Append(CultureInfo.InvariantCulture, $"    <Counters total=\"{passed + failed.Length}\" passed=\"{passed}\" failed=\"{failed.Length}\" />\n")
            .Append("  </ResultSummary>\n</TestRun>\n");

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), builder.ToString());
    }
}
