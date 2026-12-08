using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Searches what the agent remembers from earlier runs.
/// </summary>
/// <param name="store">Keeps the memory.</param>
public sealed class RecallTool(IMemoryStore store) : ITool
{
    private const int maxResults = 10;

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "recall",
        "Searches the notes and the outcomes of earlier runs in this workspace. With a query the best matches are returned first;"
        + " without a query the latest entries are returned.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "query": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var query = ToolJson.GetOptionalString(call.Arguments, "query", string.Empty);
        var entries = await store.ReadAsync(cancellationToken);
        var selected = string.IsNullOrWhiteSpace(query)
            ? [.. entries.OrderByDescending(entry => entry.CreatedAt).Take(maxResults)]
            : MemorySearch.Rank(entries, query, maxResults);

        return new(call.Id, ToolStatus.Succeeded, selected.Count == 0 ? "Nothing is remembered about this." : MemoryFormatter.Format(selected));
    }
}
