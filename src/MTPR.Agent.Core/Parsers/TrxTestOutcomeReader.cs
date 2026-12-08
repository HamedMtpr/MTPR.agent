using System.Xml;
using System.Xml.Linq;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads the names of the passed and of the failed tests from the result files that <c>dotnet test</c> writes with the <c>trx</c> logger.
/// </summary>
internal static class TrxTestOutcomeReader
{
    private const string passedOutcome = "Passed";
    private const string failedOutcome = "Failed";

    /// <param name="directory">The results directory of one test run.</param>
    /// <returns>The outcomes of every readable result file, or <see langword="null"/> when the directory has none.</returns>
    public static TestOutcomes? Read(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        List<string> passed = [];
        List<string> failed = [];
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

            foreach (var result in document.Descendants(document.Root!.Name.Namespace + "UnitTestResult"))
            {
                var name = (string?)result.Attribute("testName");
                var outcome = (string?)result.Attribute("outcome");

                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                if (outcome == passedOutcome)
                {
                    passed.Add(name);
                }
                else if (outcome == failedOutcome)
                {
                    failed.Add(name);
                }
            }
        }

        return readable == 0 ? null : new(passed, failed);
    }
}
