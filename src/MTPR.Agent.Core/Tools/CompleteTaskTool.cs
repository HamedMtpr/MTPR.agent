using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Checks the completion criteria before the agent gives its final answer.
/// </summary>
public sealed class CompleteTaskTool(CodingSession session, ICompletionCriteria criteria) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "complete_task",
        "Checks whether the task may be declared complete. Call it before the final answer.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {},
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var unmet = await criteria.GetUnmetAsync(session, cancellationToken);

        // The answer follows many steps after the message, and a model that is not reminded can answer in a language of its own choice.
        return unmet.Count == 0
            ? new ToolResult(call.Id, ToolStatus.Succeeded, "All completion criteria are met. Give the final answer, in the same language as the message of the user.")
            : new ToolResult(call.Id, ToolStatus.Failed, string.Join(Environment.NewLine, unmet));
    }
}
