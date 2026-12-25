using System.Text.Json;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// A step of the plan that the agent made for its work.
/// </summary>
/// <param name="Description">What the agent wants to do.</param>
/// <param name="IsDone">Whether it is done.</param>
/// <param name="IsInProgress">Whether the agent works on it.</param>
public sealed record PlanStep(string Description, bool IsDone, bool IsInProgress)
{
    /// <summary>
    /// The tool with which the agent writes its plan down.
    /// </summary>
    internal const string Tool = "update_plan";

    /// <summary>
    /// Reads the steps of a plan.
    /// </summary>
    /// <param name="arguments">What the tool that writes the plan was called with. A model can call it with anything.</param>
    /// <returns>The steps; empty when the arguments hold none.</returns>
    internal static IReadOnlyList<PlanStep> ReadAll(JsonElement arguments) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array
            ? [.. steps.EnumerateArray().Where(step => step.ValueKind == JsonValueKind.Object).Select(read)]
            : [];

    private static PlanStep read(JsonElement step)
    {
        var status = textOf(step, "status");

        return new(textOf(step, "description"), status == "done", status == "in_progress");
    }

    private static string textOf(JsonElement step, string name) =>
        step.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
