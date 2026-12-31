using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class FindReferencesToolTests : WorkspaceTestBase
{
    private static readonly SymbolReference[] places =
    [
        new("tests/Shop.Tests/OrderTests.cs", 9, SymbolReferenceRole.Creation, "Shop.Tests.OrderTests.Create", "var order = new Order();"),
        new("src/Shop/Invoice.cs", 12, SymbolReferenceRole.Type, "Shop.Invoice", "private Order order;"),
        new("src/Shop/Invoice.cs", 7, SymbolReferenceRole.Call, "Shop.Invoice.Pay", "Order();"),
        new("src/Shop/Billing/Payment.cs", 4, SymbolReferenceRole.Use, string.Empty, "using Order = Shop.Order;"),
        new("tests/Shop.Tests/OrderTests.cs", 3, SymbolReferenceRole.Declaration, "Shop.Tests", "class Order { }"),
        new("src/Shop/Order.cs", 3, SymbolReferenceRole.Declaration, "Shop", "public class Order")
    ];

    [Fact]
    public async Task ExecuteAsync_Should_ListDeclarationsFirst_ThenProductionCodeBeforeTestCode()
    {
        var actual = await execute("""{ "name": "Order" }""", places);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Should().Be(
            """
            src/Shop/Order.cs:3: declaration in Shop
                public class Order
            tests/Shop.Tests/OrderTests.cs:3: declaration in Shop.Tests
                class Order { }
            src/Shop/Billing/Payment.cs:4: use
                using Order = Shop.Order;
            src/Shop/Invoice.cs:7: call in Shop.Invoice.Pay
                Order();
            src/Shop/Invoice.cs:12: type in Shop.Invoice
                private Order order;
            tests/Shop.Tests/OrderTests.cs:9: creation in Shop.Tests.OrderTests.Create
                var order = new Order();
            """.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("src/Shop/Invoice.cs", 2)]
    [InlineData("src/Shop/Billing", 1)]
    [InlineData("src/Shop", 4)]
    [InlineData("src/Shop/", 4)]
    [InlineData("src/Sho", 0)]
    [InlineData("tests", 2)]
    [InlineData(".", 6)]
    public async Task ExecuteAsync_Should_ListOnlyThePlacesBelowThePath(string path, int expected)
    {
        var actual = await execute(JsonSerializer.Serialize(new { name = "Order", path }), places);

        headers(actual).Should().HaveCount(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FollowTheFileSystem_When_ThePathIsWrittenInAnotherCase()
    {
        Directory.CreateDirectory(PathOf("src/Shop"));
        await File.WriteAllTextAsync(PathOf("src/Shop/Invoice.cs"), "class Invoice { }", TestContext.Current.CancellationToken);

        var actual = await execute("""{ "name": "Order", "path": "SRC/shop/invoice.cs" }""", places);

        headers(actual).Should().HaveCount(File.Exists(PathOf("SRC/shop/invoice.cs")) ? 2 : 0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_SearchTheTrimmedName()
    {
        var finder = new StubReferenceFinder();

        await new FindReferencesTool(finder, PathPolicy, Root)
            .ExecuteAsync(CreateCall("find_references", """{ "name": "  Order " }"""), TestContext.Current.CancellationToken);

        finder.Names.Should().Equal("Order");
    }

    [Theory]
    [InlineData("Shop.Order")]
    [InlineData("Order.Pay()")]
    [InlineData("two words")]
    [InlineData("1st")]
    [InlineData("")]
    public async Task ExecuteAsync_Should_Fail_When_TheNameIsNotAnIdentifier(string name)
    {
        var finder = new StubReferenceFinder(0, places);
        var tool = new FindReferencesTool(finder, PathPolicy, Root);

        var actual = await tool.ExecuteAsync(CreateCall("find_references", JsonSerializer.Serialize(new { name })), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith($"'{name}' is not a name.");
        finder.Names.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheFirstPlacesAndCountTheRest_When_ThereAreTooMany()
    {
        var many = Enumerable.Range(1, 103)
            .Select(line => new SymbolReference("src/Many.cs", line, SymbolReferenceRole.Use, "Many", "Order.Use();"))
            .ToArray();

        var actual = await execute("""{ "name": "Order" }""", many);

        headers(actual).Should().HaveCount(100);
        actual.Content.Should().EndWith("(3 more places; narrow the path.)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatTheSearchIsIncomplete_When_FilesWereSkipped()
    {
        var tool = new FindReferencesTool(new StubReferenceFinder(4, places[0]), PathPolicy, Root);

        var actual = await tool.ExecuteAsync(CreateCall("find_references", """{ "name": "Order" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().EndWith("(4 C# files were not searched because of the limits of the index.)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatNothingWasFound()
    {
        var actual = await execute("""{ "name": "Invoice" }""");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("No references found.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var act = () => execute("""{ "name": "Order", "path": "../elsewhere" }""", places);

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Fact]
    public void Definition_Should_RequireOnlyTheName()
    {
        var definition = new FindReferencesTool(new StubReferenceFinder(), PathPolicy, Root).Definition;

        definition.Name.Should().Be("find_references");
        definition.ParametersSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal("name");
    }

    private Task<ToolResult> execute(string arguments, params SymbolReference[] references) =>
        new FindReferencesTool(new StubReferenceFinder(0, references), PathPolicy, Root)
            .ExecuteAsync(CreateCall("find_references", arguments), TestContext.Current.CancellationToken);

    private static IEnumerable<string> headers(ToolResult result) =>
        result.Content.ReplaceLineEndings("\n").Split('\n').Where(line => line.Length > 0 && !line.StartsWith(' ') && !line.StartsWith('(') && line != "No references found.");
}
