using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Finds the declarations that match a description best. The search compares the words of the description with the words
/// inside the names, the signatures and the documentation comments of the declarations, and ranks the matches by relevance.
/// </summary>
/// <param name="index">Knows the declarations of the workspace.</param>
public sealed class SearchCodeTool(ISymbolIndex index) : ITool
{
    private const int maxResults = 20;
    private const double testCodeWeight = 0.5;

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "search_code",
        "Finds the C# declarations that match a description, such as 'validate commit message' or 'parse project references'."
        + " Compares the words of the query with the words inside names, signatures and documentation comments and returns the best matches first."
        + " The form of a word does not matter: 'parse' also finds 'Parser' and 'parsing'."
        + " Use it when the name is not known; use find_symbols for a known name and search_files for literal text.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "query": { "type": "string" }
              },
              "required": ["query"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var query = ToolJson.GetString(call.Arguments, "query");
        var snapshot = await index.GetSnapshotAsync(cancellationToken);
        var symbols = snapshot.Files.SelectMany(file => file.Symbols).ToList();
        // The names of tests describe behavior in many words and would crowd out the code they test.
        var matches = RelevanceRanker.Rank(
            symbols,
            textOf,
            symbol => RepositoryPath.IsTestPath(symbol.Path) ? testCodeWeight : 1,
            query,
            maxResults);

        return new(call.Id, ToolStatus.Succeeded, SymbolFormatter.Format(matches, matches.Count, snapshot.SkippedFiles));
    }

    // The name counts three times and the enclosing type twice: a declaration is first of all what it is called.
    private static string textOf(CodeSymbol symbol) =>
        $"{symbol.Name} {symbol.Name} {symbol.Name} {symbol.ContainingType} {symbol.ContainingType} {symbol.Namespace} {symbol.Signature} {symbol.Summary} {symbol.Path}";
}
