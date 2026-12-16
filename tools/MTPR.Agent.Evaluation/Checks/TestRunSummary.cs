using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// The counts of a test run, read from the result files that the test runner wrote. The text that a test run prints depends on the
/// language of the machine; the result files do not.
/// </summary>
/// <param name="Total">The number of tests.</param>
/// <param name="Passed">The number of tests that passed.</param>
/// <param name="Failed">The number of tests that failed.</param>
/// <param name="FailedTests">The names of the tests that failed.</param>
internal sealed record TestRunSummary(int Total, int Passed, int Failed, IReadOnlyList<string> FailedTests)
{
    private const string failedOutcome = "Failed";

    /// <summary>
    /// Reads the result files of a test run.
    /// </summary>
    /// <param name="directory">The directory that the test runner wrote its results to.</param>
    /// <returns>The counts of all result files together, or <see langword="null"/> when no test ran: the build failed, or no project has tests.</returns>
    public static TestRunSummary? Read(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var total = 0;
        var passed = 0;
        var failed = 0;
        List<string> failedTests = [];

        foreach (var file in Directory.EnumerateFiles(directory, "*.trx", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            XElement root;

            try
            {
                root = XDocument.Load(file).Root!;
            }
            catch (XmlException)
            {
                // A file that was cut off belongs to a run that did not finish.
                return null;
            }

            var counters = root.Descendants().FirstOrDefault(element => element.Name.LocalName == "Counters");

            total += numberOf(counters, "total");
            passed += numberOf(counters, "passed");
            failed += numberOf(counters, "failed");
            failedTests.AddRange(root.Descendants()
                .Where(element => element.Name.LocalName == "UnitTestResult" && (string?)element.Attribute("outcome") == failedOutcome)
                .Select(element => (string?)element.Attribute("testName") ?? string.Empty));
        }

        return total == 0 ? null : new(total, passed, failed, failedTests);
    }

    private static int numberOf(XElement? counters, string name) =>
        int.TryParse((string?)counters?.Attribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
