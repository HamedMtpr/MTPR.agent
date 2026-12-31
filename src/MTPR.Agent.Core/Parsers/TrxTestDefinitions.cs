using System.Xml.Linq;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Finds the test that a result of a <c>trx</c> file belongs to. The file defines every test once, with its assembly, its method and the identifier
/// that the test framework gave to it, and each result refers to a definition by the identifier.
/// </summary>
/// <remarks>
/// The identifier alone does not name a test. A framework that finds the rows of a theory only while the theory runs gives all of them the
/// identifier of the method. And xUnit v3 computes it from the full path of the assembly, so for a method that is the test it is left out:
/// the assembly and the method name such a test, wherever the workspace lies.
/// </remarks>
internal sealed class TrxTestDefinitions
{
    // xUnit writes three middle dots where it cuts an argument off, other frameworks write dots or an ellipsis.
    private static readonly string[] marksOfACut = ["\u00B7\u00B7\u00B7", "...", "\u2026"];

    private readonly XNamespace ns;
    private readonly Dictionary<string, Definition> definitions = new(StringComparer.Ordinal);

    /// <param name="run">The root element of the result file.</param>
    /// <param name="places">Names the assemblies relative to the workspace whose tests ran.</param>
    public TrxTestDefinitions(XElement run, PathIdentity places)
    {
        Dictionary<string, string> assemblies = new(StringComparer.Ordinal);

        ns = run.Name.Namespace;

        foreach (var test in run.Descendants(ns + "UnitTest"))
        {
            var method = test.Element(ns + "TestMethod");
            var id = textOf(test, "id");
            var path = textOf(method, "codeBase");
            var className = textOf(method, "className");
            var methodName = textOf(method, "name");

            // A definition that leaves one of these open does not tell its test from the others.
            if (new[] { id, path, className, methodName }.Contains(string.Empty))
            {
                continue;
            }

            if (!assemblies.TryGetValue(path, out var assembly))
            {
                assembly = places.OfReported(path);
                assemblies.Add(path, assembly);
            }

            definitions.TryAdd(id, new(assembly, className, methodName, textOf(test, "name")));
        }
    }

    /// <param name="result">A result of the file.</param>
    /// <returns>The test of the result, or <see langword="null"/> when the file does not say enough to know it again in another run.</returns>
    public TestIdentity? Find(XElement result)
    {
        // The result that MSTest writes for a method with rows sums up the results of its rows. It passes as soon as the row that failed is gone.
        if (!definitions.TryGetValue(textOf(result, "testId"), out var test) || result.Element(ns + "InnerResults") is not null)
        {
            return null;
        }

        var name = textOf(result, "testName");
        var method = $"{test.ClassName}.{test.MethodName}";

        if (name == method || name == test.MethodName)
        {
            // NUnit counts the arguments to the name of the method, and there they can be cut off like everywhere else.
            return test.MethodName.Contains('(') && isCut(name) ? null : new(test.Assembly, method, name, string.Empty);
        }

        // The framework knew the case before the tests ran, so the identifier belongs to the case. Otherwise it is that of the method, and the name
        // says which case it is, unless a part of it is missing.
        if (name == test.Name)
        {
            return new(test.Assembly, method, name, textOf(result, "testId"));
        }

        return isCut(name) ? null : new(test.Assembly, method, name, string.Empty);
    }

    private static bool isCut(string name) => marksOfACut.Any(mark => name.Contains(mark, StringComparison.Ordinal));

    private static string textOf(XElement? element, string attribute) => (string?)element?.Attribute(attribute) ?? string.Empty;

    private sealed record Definition(string Assembly, string ClassName, string MethodName, string Name);
}
