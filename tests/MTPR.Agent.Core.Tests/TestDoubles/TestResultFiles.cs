using System.Xml.Linq;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Writes result files as <c>dotnet test</c> does with the <c>trx</c> logger, reduced to what the agent reads.
/// </summary>
internal static class TestResultFiles
{
    private static readonly XNamespace ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    /// <returns>A file that names its tests and does not say which test a name stands for.</returns>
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

    /// <returns>A file with a result for every test, and with one definition for all results that have the same identifier.</returns>
    public static string CreateWithDefinitions(params DefinedTest[] tests) =>
        new XElement(
            ns + "TestRun",
            new XElement(ns + "Results", tests.Select(resultOf)),
            new XElement(ns + "TestDefinitions", tests.DistinctBy(test => test.Id).Select(definitionOf)))
            .ToString();

    private static XElement resultOf(DefinedTest test) =>
        new(
            ns + "UnitTestResult",
            new XAttribute("testId", test.Id),
            new XAttribute("testName", test.Name),
            new XAttribute("outcome", test.Outcome),
            test.Rows.Length == 0 ? null : new XElement(ns + "InnerResults", test.Rows.Select(resultOf)));

    private static XElement definitionOf(DefinedTest test) =>
        new(
            ns + "UnitTest",
            new XAttribute("name", test.DefinedName),
            new XAttribute("id", test.Id),
            new XElement(
                ns + "TestMethod",
                new XAttribute("codeBase", test.Assembly),
                new XAttribute("className", test.ClassName),
                new XAttribute("name", test.MethodName)));
}
