using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Finds the declarations of types and members in the symbol index by name, kind and location.
/// </summary>
/// <param name="index">Knows the declarations of the workspace.</param>
/// <param name="pathPolicy">Confines the searched location to the workspace.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
public sealed class FindSymbolsTool(ISymbolIndex index, IPathPolicy pathPolicy, string workspaceRoot) : ITool
{
    private const int maxResults = 50;
    private const int exactMatch = 0;
    private const int prefixMatch = 1;
    private const int partialMatch = 2;
    private const string workspaceScope = ".";

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "find_symbols",
        "Finds declarations of C# types and members by name (case-insensitive; exact matches first, then names that start with or contain the query)."
        + " A query with dots, such as 'Parser.ParseAsync', matches the end of the full name. Without a query every declaration below the path is listed,"
        + " which gives the outline of a file. Returns 'path:line: kind full name', the signature and the documentation summary.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "query": { "type": "string" },
                "kind": {
                  "type": "string",
                  "enum": [
                    "class", "struct", "interface", "record", "record_struct", "enum", "delegate",
                    "method", "constructor", "property", "field", "event", "enum_member"
                  ]
                },
                "path": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var query = ToolJson.GetOptionalString(call.Arguments, "query", string.Empty).Trim();
        var kind = ToolJson.GetOptionalString(call.Arguments, "kind", string.Empty);
        var scope = RepositoryPath.ToRelative(workspaceRoot, pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", workspaceScope)));
        var snapshot = await index.GetSnapshotAsync(cancellationToken);

        var matches = snapshot.Files
            .Where(file => isInScope(file.Path, scope))
            .SelectMany(file => file.Symbols)
            .Where(symbol => kind.Length == 0 || SymbolFormatter.NameOf(symbol.Kind) == kind)
            .Select(symbol => (Symbol: symbol, Rank: rank(symbol, query)))
            .Where(match => match.Rank is not null)
            .OrderBy(match => match.Rank)
            .ThenBy(match => RepositoryPath.IsTestPath(match.Symbol.Path))
            .ThenBy(match => match.Symbol.Path, StringComparer.Ordinal)
            .ThenBy(match => match.Symbol.Line)
            .Select(match => match.Symbol)
            .ToList();

        return new(
            call.Id,
            ToolStatus.Succeeded,
            SymbolFormatter.Format([.. matches.Take(maxResults)], matches.Count, snapshot.SkippedFiles));
    }

    private static bool isInScope(string path, string scope) =>
        scope == workspaceScope
        || path.Equals(scope, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith($"{scope}/", StringComparison.OrdinalIgnoreCase);

    /// <returns>The rank of the match, lower is better; <see langword="null"/> when the declaration does not match.</returns>
    private static int? rank(CodeSymbol symbol, string query)
    {
        if (query.Contains('.'))
        {
            return symbol.QualifiedName.Equals(query, StringComparison.OrdinalIgnoreCase)
                || symbol.QualifiedName.EndsWith($".{query}", StringComparison.OrdinalIgnoreCase)
                    ? exactMatch
                    : null;
        }

        if (symbol.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
        {
            return exactMatch;
        }

        if (symbol.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return prefixMatch;
        }

        return symbol.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ? partialMatch : null;
    }
}
