using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Lets the agent record the progress of the task: what was done, what was found out and what remains.
/// The notes are part of the checkpoint of the task, so a later run can continue from them.
/// </summary>
public sealed class RecordProgressTool(CodingSession session) : ITool
{
    private const int maxCharacters = 4_000;

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "record_progress",
        "Replaces the progress notes of the task: what was done, what was found out, such as the cause of a bug, and what remains."
        + " The notes are kept with the task, so that it can be continued after an interruption without the conversation. Keep them current.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "notes": { "type": "string" }
              },
              "required": ["notes"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var notes = ToolJson.GetString(call.Arguments, "notes").Trim();

        if (notes.Length is 0 or > maxCharacters)
        {
            return Task.FromResult(new ToolResult(
                call.Id,
                ToolStatus.Failed,
                $"The notes need text of at most {maxCharacters} characters. Keep what matters for continuing the task."));
        }

        session.SetProgressNotes(notes);

        return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, $"Progress recorded ({notes.Length} characters)."));
    }
}
