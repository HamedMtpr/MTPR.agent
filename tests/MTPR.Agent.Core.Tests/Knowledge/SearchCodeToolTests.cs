using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class SearchCodeToolTests : WorkspaceTestBase
{
    private static readonly SourceFileSymbols validators = KnowledgeTestData.File(
        "src/Validators/CommitMessageValidator.cs",
        KnowledgeTestData.Symbol(
            "CommitMessageValidator",
            CodeSymbolKind.Class,
            @namespace: "App.Validators",
            signature: "public static class CommitMessageValidator",
            summary: "Checks that a commit subject follows the format of the commit guide."),
        KnowledgeTestData.Symbol(
            "IsValid",
            containingType: "CommitMessageValidator",
            @namespace: "App.Validators",
            line: 9,
            signature: "public static bool IsValid(string message)",
            summary: "Determines whether the first line of the message matches the expected format."));

    private static readonly SourceFileSymbols parsers = KnowledgeTestData.File(
        "src/Parsers/ProjectParser.cs",
        KnowledgeTestData.Symbol("ProjectParser", CodeSymbolKind.Class, @namespace: "App.Parsers", summary: "Reads MSBuild project files."),
        KnowledgeTestData.Symbol("ParseAsync", containingType: "ProjectParser", @namespace: "App.Parsers", line: 14));


    [Fact]
    public async Task ExecuteAsync_Should_FindDeclarationsByTheWordsOfADescription()
    {
        var actual = await execute("validate the format of a commit message", parsers, validators);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        headers(actual).Should().Equal(
            "src/Validators/CommitMessageValidator.cs:1: class App.Validators.CommitMessageValidator",
            "src/Validators/CommitMessageValidator.cs:9: method App.Validators.CommitMessageValidator.IsValid");
    }

    [Fact]
    public async Task ExecuteAsync_Should_FindADeclarationByItsDocumentationSummary()
    {
        var actual = await execute("msbuild", validators, parsers);

        headers(actual).Should().Equal("src/Parsers/ProjectParser.cs:1: class App.Parsers.ProjectParser");
    }

    [Fact]
    public async Task ExecuteAsync_Should_RankTestCodeBelowEquallyRelevantCode()
    {
        // The same declaration in two files of the same length: without a weight the first file would win.
        var inTests = KnowledgeTestData.File("test/Billing/Pay.cs", KnowledgeTestData.Symbol("Pay", signature: "public void Pay()"));
        var inSource = KnowledgeTestData.File("main/Billing/Pay.cs", KnowledgeTestData.Symbol("Pay", signature: "public void Pay()"));

        var actual = await execute("pay", inTests, inSource);

        headers(actual).Should().Equal("main/Billing/Pay.cs:1: method Pay", "test/Billing/Pay.cs:1: method Pay");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnAtMostTwentyDeclarations()
    {
        var many = KnowledgeTestData.File(
            "src/Many.cs",
            [.. Enumerable.Range(1, 25).Select(index => KnowledgeTestData.Symbol($"ParseItem{index}", line: index))]);

        var actual = await execute("parse", many);

        headers(actual).Should().HaveCount(20);
        actual.Content.Should().NotContain("more symbols");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatNothingWasFound_AndThatTheIndexIsIncomplete()
    {
        var tool = new SearchCodeTool(new StubSymbolIndex(new SymbolIndexSnapshot([parsers], 2)));

        var actual = await tool.ExecuteAsync(CreateCall("search_code", """{ "query": "invoice" }"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Should().Be("No symbols found.\n(The index does not cover 2 C# files because of its limits.)");
    }

    [Fact]
    public void Definition_Should_RequireAQuery()
    {
        var definition = new SearchCodeTool(new StubSymbolIndex()).Definition;

        definition.Name.Should().Be("search_code");
        definition.ParametersSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal("query");
    }

    private static Task<ToolResult> execute(string query, params SourceFileSymbols[] files) =>
        new SearchCodeTool(new StubSymbolIndex(files))
            .ExecuteAsync(CreateCall("search_code", System.Text.Json.JsonSerializer.Serialize(new { query })), TestContext.Current.CancellationToken);

    private static IEnumerable<string> headers(ToolResult result) =>
        result.Content.ReplaceLineEndings("\n").Split('\n').Where(line => line.Length > 0 && !line.StartsWith(' ') && !line.StartsWith('(') && line != "No symbols found.");
}
