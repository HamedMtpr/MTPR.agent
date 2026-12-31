using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class FindSymbolsToolTests : WorkspaceTestBase
{
    private static readonly SourceFileSymbols orders = KnowledgeTestData.File(
        "src/Shop/Order.cs",
        KnowledgeTestData.Symbol("Order", CodeSymbolKind.Class, @namespace: "Shop", line: 3, signature: "public class Order", summary: "An order."),
        KnowledgeTestData.Symbol("Pay", CodeSymbolKind.Method, containingType: "Order", @namespace: "Shop", line: 5),
        KnowledgeTestData.Symbol("PayLater", CodeSymbolKind.Method, containingType: "Order", @namespace: "Shop", line: 9),
        KnowledgeTestData.Symbol("Repay", CodeSymbolKind.Method, containingType: "Order", @namespace: "Shop", line: 12));

    private static readonly SourceFileSymbols payments = KnowledgeTestData.File(
        "src/Shop/Billing/Payment.cs",
        KnowledgeTestData.Symbol("Payment", CodeSymbolKind.Record, @namespace: "Shop.Billing", line: 1),
        KnowledgeTestData.Symbol("Pay", CodeSymbolKind.Property, containingType: "Payment", @namespace: "Shop.Billing", line: 2));

    private static readonly SourceFileSymbols tests = KnowledgeTestData.File(
        "tests/Shop.Tests/OrderTests.cs",
        KnowledgeTestData.Symbol("Pay", CodeSymbolKind.Method, containingType: "OrderTests", @namespace: "Shop.Tests", line: 7));

    [Fact]
    public async Task ExecuteAsync_Should_ReturnExactMatchesFirst_ThenPrefixesThenParts_AndTestCodeLast()
    {
        var actual = await execute("""{ "query": "pay" }""", tests, payments, orders);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        headers(actual).Should().Equal(
            "src/Shop/Billing/Payment.cs:2: property Shop.Billing.Payment.Pay",
            "src/Shop/Order.cs:5: method Shop.Order.Pay",
            "tests/Shop.Tests/OrderTests.cs:7: method Shop.Tests.OrderTests.Pay",
            "src/Shop/Billing/Payment.cs:1: record Shop.Billing.Payment",
            "src/Shop/Order.cs:9: method Shop.Order.PayLater",
            "src/Shop/Order.cs:12: method Shop.Order.Repay");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowSignatureAndSummary()
    {
        var actual = await execute("""{ "query": "Order", "kind": "class" }""", orders);

        actual.Content.ReplaceLineEndings("\n").Should().Be("src/Shop/Order.cs:3: class Shop.Order\n    public class Order\n    // An order.");
    }

    [Theory]
    [InlineData("Order.Pay", "src/Shop/Order.cs:5: method Shop.Order.Pay")]
    [InlineData("shop.order.pay", "src/Shop/Order.cs:5: method Shop.Order.Pay")]
    [InlineData("Billing.Payment", "src/Shop/Billing/Payment.cs:1: record Shop.Billing.Payment")]
    public async Task ExecuteAsync_Should_MatchTheEndOfTheFullName_When_QueryContainsDots(string query, string expected)
    {
        var actual = await execute(JsonSerializer.Serialize(new { query }), orders, payments, tests);

        headers(actual).Should().Equal(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FindNothing_When_QualifiedQueryMatchesOnlyAPartOfAName()
    {
        var actual = await execute("""{ "query": "rder.Pay" }""", orders);

        actual.Content.Should().Be("No symbols found.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnOnlyTheGivenKind()
    {
        var actual = await execute("""{ "query": "pay", "kind": "property" }""", orders, payments);

        headers(actual).Should().Equal("src/Shop/Billing/Payment.cs:2: property Shop.Billing.Payment.Pay");
    }

    [Theory]
    [InlineData("src/Shop/Order.cs", 4)]
    [InlineData("src/Shop/Billing", 2)]
    [InlineData("src/Shop", 6)]
    [InlineData("src/Shop/", 6)]
    [InlineData("src/Sho", 0)]
    [InlineData(".", 7)]
    public async Task ExecuteAsync_Should_ListEveryDeclarationBelowThePath_When_NoQueryIsGiven(string path, int expected)
    {
        var actual = await execute(JsonSerializer.Serialize(new { path }), orders, payments, tests);

        headers(actual).Should().HaveCount(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FollowTheFileSystem_When_ThePathIsWrittenInAnotherCase()
    {
        Directory.CreateDirectory(PathOf("src/Shop"));
        await File.WriteAllTextAsync(PathOf("src/Shop/Order.cs"), "class Order { }", TestContext.Current.CancellationToken);

        var actual = await execute("""{ "path": "SRC/shop/order.cs" }""", orders, payments, tests);

        headers(actual).Should().HaveCount(File.Exists(PathOf("SRC/shop/order.cs")) ? 4 : 0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ListTheOutlineOfAFileInDeclarationOrder()
    {
        var actual = await execute("""{ "path": "src/Shop/Order.cs" }""", payments, orders);

        headers(actual).Should().Equal(
            "src/Shop/Order.cs:3: class Shop.Order",
            "src/Shop/Order.cs:5: method Shop.Order.Pay",
            "src/Shop/Order.cs:9: method Shop.Order.PayLater",
            "src/Shop/Order.cs:12: method Shop.Order.Repay");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheFirstMatchesAndCountTheRest_When_ThereAreTooMany()
    {
        var many = KnowledgeTestData.File(
            "src/Many.cs",
            [.. Enumerable.Range(1, 53).Select(index => KnowledgeTestData.Symbol($"Item{index}", line: index))]);

        var actual = await execute("{}", many);

        headers(actual).Should().HaveCount(50);
        actual.Content.Should().EndWith("(3 more symbols; narrow the query, the kind or the path.)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatTheIndexIsIncomplete_When_FilesWereSkipped()
    {
        var tool = new FindSymbolsTool(new StubSymbolIndex(new SymbolIndexSnapshot([orders], 4)), PathPolicy, Root);

        var actual = await tool.ExecuteAsync(CreateCall("find_symbols", """{ "query": "Order" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().EndWith("(The index does not cover 4 C# files because of its limits.)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatNothingWasFound()
    {
        var actual = await execute("""{ "query": "Invoice" }""", orders);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("No symbols found.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var act = () => execute("""{ "path": "../elsewhere" }""", orders);

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Fact]
    public void Definition_Should_OfferEveryKindOfSymbol()
    {
        var definition = new FindSymbolsTool(new StubSymbolIndex(), PathPolicy, Root).Definition;

        var kinds = definition.ParametersSchema
            .GetProperty("properties")
            .GetProperty("kind")
            .GetProperty("enum")
            .EnumerateArray()
            .Select(kind => kind.GetString());

        definition.Name.Should().Be("find_symbols");
        kinds.Should().Equal(Enum.GetValues<CodeSymbolKind>().Select(SymbolFormatter.NameOf));
    }

    private Task<ToolResult> execute(string arguments, params SourceFileSymbols[] files) =>
        new FindSymbolsTool(new StubSymbolIndex(files), PathPolicy, Root)
            .ExecuteAsync(CreateCall("find_symbols", arguments), TestContext.Current.CancellationToken);

    private static IEnumerable<string> headers(ToolResult result) =>
        result.Content.ReplaceLineEndings("\n").Split('\n').Where(line => line.Length > 0 && !line.StartsWith(' ') && !line.StartsWith('(') && line != "No symbols found.");
}
