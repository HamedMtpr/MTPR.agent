using System.Globalization;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Lets the agent record and update the plan for the task.
/// </summary>
public sealed class UpdatePlanTool(CodingSession session) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "update_plan",
        "Replaces the task plan. Status is one of: pending, in_progress, done.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "steps": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "description": { "type": "string" },
                      "status": { "type": "string", "enum": ["pending", "in_progress", "done"] }
                    },
                    "required": ["description", "status"],
                    "additionalProperties": false
                  }
                }
              },
              "required": ["steps"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var steps = call.Arguments
            .GetProperty("steps")
            .EnumerateArray()
            .Select(toStep)
            .ToList();

        session.SetPlan(steps);

        var builder = new StringBuilder("Plan updated:");

        foreach (var step in steps)
        {
            builder.AppendLine().Append(CultureInfo.InvariantCulture, $"[{step.Status}] {step.Description}");
        }

        return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, builder.ToString()));
    }

    private static PlanStep toStep(JsonElement element) =>
        new(
            ToolJson.GetString(element, "description"),
            ToolJson.GetString(element, "status") switch
            {
                "done" => PlanStepStatus.Done,
                "in_progress" => PlanStepStatus.InProgress,
                _ => PlanStepStatus.Pending
            });
}
