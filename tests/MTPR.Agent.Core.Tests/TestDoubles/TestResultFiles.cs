using System.Xml.Linq;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Writes result files as <c>dotnet test</c> does with the <c>trx</c> logger, reduced to what the agent reads.
/// </summary>
internal static class TestResultFiles
{
    private static readonly XNamespace ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    public static string Create(params (string Name, string Outcome)[] results) =>
        new XElement(
            ns + "TestRun",
            new XElement(
                ns + "Results",
                results.Select(result => new XElement(
                    ns + "UnitTestResult",
                    new XAttribute("testName", result.Name),
                    new XAttribute("outcome", result.Outcome)))))
            .ToString();
}
