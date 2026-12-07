using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class SearchDocumentationToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ShowLocationHeadingsAndTextOfEverySection()
    {
        var documentation = new StubDocumentationIndex(
            new DocumentSection("docs/payment.md", "Payment > Card", 12, "A card is charged once."),
            new DocumentSection("C:/handbook/rules.md", "Rules", 1, "Every order needs an invoice."));
        var tool = new SearchDocumentationTool(documentation);

        var actual = await tool.ExecuteAsync(CreateCall("search_documentation", """{ "query": "how is a card charged" }"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "docs/payment.md:12: Payment > Card",
            "A card is charged once.",
            "",
            "C:/handbook/rules.md:1: Rules",
            "Every order needs an invoice.");
        documentation.Searches.Should().Equal(("how is a card charged", 5));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShortenALongSection()
    {
        var tool = new SearchDocumentationTool(new StubDocumentationIndex(new DocumentSection("docs/long.md", "Long", 1, new string('x', 2_000))));

        var actual = await tool.ExecuteAsync(CreateCall("search_documentation", """{ "query": "long" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().EndWith($"{new string('x', 1_500)} [...]");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatNothingWasFound()
    {
        var tool = new SearchDocumentationTool(new StubDocumentationIndex());

        var actual = await tool.ExecuteAsync(CreateCall("search_documentation", """{ "query": "invoice" }"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("No documentation found.");
    }

    [Fact]
    public void Definition_Should_RequireAQuery()
    {
        var definition = new SearchDocumentationTool(new StubDocumentationIndex()).Definition;

        definition.Name.Should().Be("search_documentation");
        definition.ParametersSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal("query");
    }
}
