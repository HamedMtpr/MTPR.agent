using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Stores a note in the memory of the agent, so that later runs know it.
/// </summary>
/// <param name="store">Keeps the memory.</param>
/// <param name="timeProvider">The clock that dates the note.</param>
public sealed class RememberTool(IMemoryStore store, TimeProvider timeProvider) : ITool
{
    private const int maxTitleCharacters = 120;
    private const int maxContentCharacters = 2_000;

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "remember",
        "Stores a note for later runs in this workspace, such as a decision, a convention or a fact that was expensive to find out."
        + " A note with the title of an earlier note replaces it. Do not store secrets.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "title": { "type": "string" },
                "content": { "type": "string" }
              },
              "required": ["title", "content"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var title = ContextText.SingleLine(ToolJson.GetString(call.Arguments, "title"));
        var content = ToolJson.GetString(call.Arguments, "content").Trim();

        if (title.Length is 0 or > maxTitleCharacters || content.Length is 0 or > maxContentCharacters)
        {
            return new(
                call.Id,
                ToolStatus.Failed,
                $"A note needs a title of at most {maxTitleCharacters} characters and content of at most {maxContentCharacters} characters.");
        }

        await store.SaveAsync(new(MemoryKind.Note, title, content, timeProvider.GetUtcNow()), cancellationToken);

        return new(call.Id, ToolStatus.Succeeded, $"Remembered: {title}");
    }
}
