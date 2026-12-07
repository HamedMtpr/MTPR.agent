using System.Globalization;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Finds the sections of the documentation that match a question best.
/// </summary>
/// <param name="documentation">Retrieves sections of the documentation.</param>
public sealed class SearchDocumentationTool(IDocumentationIndex documentation) : ITool
{
    private const int maxResults = 5;
    private const int maxSectionCharacters = 1_500;

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "search_documentation",
        "Finds the sections of the Markdown documentation that match a question, the best matches first."
        + " Returns 'path:line: headings' and the text of each section; long sections are shortened, read the file for the rest.",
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
        var sections = await documentation.SearchAsync(ToolJson.GetString(call.Arguments, "query"), maxResults, cancellationToken);
        var content = string.Join(
            $"{Environment.NewLine}{Environment.NewLine}",
            sections.Select(section => string.Create(
                CultureInfo.InvariantCulture,
                $"{section.Path}:{section.Line}: {section.Title}{Environment.NewLine}{ContextText.Shorten(section.Content, maxSectionCharacters)}")));

        return new(call.Id, ToolStatus.Succeeded, sections.Count == 0 ? "No documentation found." : content);
    }
}
