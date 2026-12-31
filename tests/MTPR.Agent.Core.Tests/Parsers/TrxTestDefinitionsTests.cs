using System.Xml.Linq;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Parsers;

/// <summary>
/// The names and the identifiers have the form in which xUnit, MSTest and NUnit write them.
/// </summary>
public sealed class TrxTestDefinitionsTests : RepositoryTestBase
{
    private const string assembly = "tests/bin/Debug/net10.0/Shop.Tests.dll";
    private const string method = "Shop.OrderTests.Refunds";
    private const string id = "6ac1adbb-6c0b-e107-84fd-8624db8e32ba";

    private static CancellationToken token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Shop.OrderTests.Refunds")]
    [InlineData("Refunds")]
    public void Find_Should_KnowAMethodByItsName_When_TheMethodIsTheTest(string name)
    {
        var actual = find(testOf(name));

        // xUnit writes the full name of the method, MSTest its last part. The identifier is left out, because it can change with the place of the assembly.
        actual.Should().Be(new TestIdentity(assembly, method, name, string.Empty));
    }

    [Theory]
    [InlineData("Shop.OrderTests.Refunds(reason: \"late\")")]
    [InlineData("Shop.OrderTests.Refunds(reason: \"The parcel arrived\"\u00B7\u00B7\u00B7)")]
    [InlineData("Refunds (late,5)")]
    [InlineData("A late parcel is refunded")]
    public void Find_Should_KnowACaseByItsIdentifier_When_TheFileDefinesTheCase(string name)
    {
        var actual = find(testOf(name));

        actual.Should().Be(new TestIdentity(assembly, method, name, id));
    }

    [Theory]
    [InlineData("Shop.OrderTests.Refunds")]
    [InlineData("Refunds")]
    [InlineData("A late parcel is refunded")]
    public void Find_Should_KnowACaseByItsName_When_TheFileDefinesOnlyTheMethod(string definedName)
    {
        const string name = "Shop.OrderTests.Refunds(reason: Late)";

        // The rows of such a theory were found while it ran. All of them have the identifier of the method.
        var actual = find(testOf(name) with { DefinedName = definedName });

        actual.Should().Be(new TestIdentity(assembly, method, name, string.Empty));
    }

    [Theory]
    [InlineData("Shop.OrderTests.Refunds(reason: \"The parcel arrived\"\u00B7\u00B7\u00B7)")]
    [InlineData("Shop.OrderTests.Refunds(reason: \"The parcel arrived\"...)")]
    [InlineData("Shop.OrderTests.Refunds(reasons: [Late, Broken, \u2026])")]
    public void Find_Should_ReturnNull_When_APartOfTheOnlyNameIsMissing(string name)
    {
        find(testOf(name) with { DefinedName = method }).Should().BeNull();
    }

    [Fact]
    public void Find_Should_ReadTheArgumentsFromTheNameOfTheMethod_WhereNUnitWritesThem()
    {
        const string complete = "Refunds(\"late\")";
        const string cut = "Refunds(\"The parcel arr...\")";

        find(testOf(complete) with { MethodName = complete }).Should().Be(new TestIdentity(assembly, $"Shop.OrderTests.{complete}", complete, string.Empty));
        find(testOf(cut) with { MethodName = cut }).Should().BeNull();
    }

    [Fact]
    public void Find_Should_ReturnNull_When_TheResultSumsUpItsRows_AndKnowTheRows()
    {
        var row = testOf("Refunds (late)") with { DefinedName = "Refunds" };
        var run = XElement.Parse(TestResultFiles.CreateWithDefinitions(testOf("Refunds") with { Rows = [row] }));
        TrxTestDefinitions definitions = new(run, new(Root));
        var results = resultsOf(run);

        // The sum passes as soon as the row that failed is gone.
        definitions.Find(results[0]).Should().BeNull();
        definitions.Find(results[1]).Should().Be(new TestIdentity(assembly, method, "Refunds (late)", string.Empty));
    }

    [Theory]
    [InlineData("UnitTest", "id")]
    [InlineData("TestMethod", "codeBase")]
    [InlineData("TestMethod", "className")]
    [InlineData("TestMethod", "name")]
    public void Find_Should_ReturnNull_When_TheDefinitionLeavesAPartOpen(string element, string attribute)
    {
        find(testOf(method), run => definitionPart(run, element).SetAttributeValue(attribute, null)).Should().BeNull();
        find(testOf(method), run => definitionPart(run, element).SetAttributeValue(attribute, string.Empty)).Should().BeNull();
    }

    [Fact]
    public void Find_Should_ReturnNull_When_NothingDefinesTheTest()
    {
        find(testOf(method), run => definitionPart(run, "TestMethod").Remove()).Should().BeNull();
        find(testOf(method), run => definitionPart(run, "UnitTest").Remove()).Should().BeNull();
        find(testOf(method), run => resultsOf(run)[0].SetAttributeValue("testId", null)).Should().BeNull();
        find(testOf(method), run => resultsOf(run)[0].SetAttributeValue("testId", "another")).Should().BeNull();
    }

    [Fact]
    public async Task Find_Should_NameTheAssemblyByItsPlaceInTheWorkspace_When_ALinkLeadsToTheWorkspace()
    {
        WriteFile($"real/{assembly}", "content");
        await DirectoryLink.CreateAsync(PathOf("link"), PathOf("real"), token);
        var reported = testOf(method) with { Assembly = PhysicalPath.Resolve(PathOf($"real/{assembly}")) };
        var run = XElement.Parse(TestResultFiles.CreateWithDefinitions(reported));

        var actual = new TrxTestDefinitions(run, new(PathOf("link"))).Find(resultsOf(run)[0]);

        actual!.Assembly.Should().Be(assembly);
    }

    private DefinedTest testOf(string name) => new(name, "Failed", id) { Assembly = PathOf(assembly) };

    private TestIdentity? find(DefinedTest test, Action<XElement>? change = null)
    {
        var run = XElement.Parse(TestResultFiles.CreateWithDefinitions(test));
        var result = resultsOf(run)[0];

        change?.Invoke(run);

        return new TrxTestDefinitions(run, new(Root)).Find(result);
    }

    private static List<XElement> resultsOf(XElement run) => [.. run.Descendants(run.Name.Namespace + "UnitTestResult")];

    private static XElement definitionPart(XElement run, string name) => run.Descendants(run.Name.Namespace + name).Single();
}
