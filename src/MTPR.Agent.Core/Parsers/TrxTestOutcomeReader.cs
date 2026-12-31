using System.Xml;
using System.Xml.Linq;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads which tests passed and which failed from the result files that <c>dotnet test</c> writes with the <c>trx</c> logger.
/// </summary>
internal static class TrxTestOutcomeReader
{
    private const string passedOutcome = "Passed";
    private const string failedOutcome = "Failed";

    /// <param name="directory">The results directory of one test run.</param>
    /// <param name="workspaceRoot">The workspace whose tests ran.</param>
    /// <returns>The outcomes of every readable result file, or <see langword="null"/> when the directory has none.</returns>
    public static TestOutcomes? Read(string directory, string workspaceRoot)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        PathIdentity places = new(workspaceRoot);
        List<Result> results = [];
        var readable = 0;

        foreach (var file in Directory.GetFiles(directory, "*.trx", SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal))
        {
            XDocument document;

            try
            {
                document = XDocument.Load(file);
            }
            catch (XmlException)
            {
                // A result file that was cut off says nothing. The other files are still read.
                continue;
            }

            readable++;
            addResults(results, document.Root!, places);
        }

        return readable == 0 ? null : toOutcomes(results);
    }

    private static void addResults(List<Result> results, XElement run, PathIdentity places)
    {
        TrxTestDefinitions definitions = new(run, places);

        foreach (var result in run.Descendants(run.Name.Namespace + "UnitTestResult"))
        {
            var name = (string?)result.Attribute("testName");

            if (!string.IsNullOrEmpty(name))
            {
                results.Add(new(name, (string?)result.Attribute("outcome"), definitions.Find(result)));
            }
        }
    }

    // What several results of one run share does not tell their tests apart, whatever the outcome of each is. None of them has an identity then.
    private static TestOutcomes toOutcomes(List<Result> results)
    {
        var identified = results
            .Where(result => result.Identity is not null)
            .GroupBy(result => result.Identity!)
            .Where(sharing => sharing.Count() == 1)
            .ToDictionary(sharing => sharing.Key, sharing => sharing.Single().Outcome);

        return new(
            [.. results.Where(result => result.Outcome == passedOutcome).Select(result => result.Name)],
            [.. results.Where(result => result.Outcome == failedOutcome).Select(result => result.Name)],
            [.. identified.Where(test => test.Value == passedOutcome).Select(test => test.Key)],
            [.. identified.Where(test => test.Value == failedOutcome).Select(test => test.Key)]);
    }

    private sealed record Result(string Name, string? Outcome, TestIdentity? Identity);
}
