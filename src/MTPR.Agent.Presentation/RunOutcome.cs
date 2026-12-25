using System.Globalization;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// How a run ended, in words for the user: its status, the answer of the agent, and what the run used and cost.
/// </summary>
/// <param name="Title">The status of the run, such as <c>Succeeded</c> or <c>Resource limit reached</c>.</param>
/// <param name="Succeeded">Whether the agent ended the run as succeeded.</param>
/// <param name="Summary">The final answer of the agent, or why the run ended without one.</param>
/// <param name="Cost">The cost of the run, or why it is not known.</param>
/// <param name="Usage">What the run used, one line for each kind of use.</param>
public sealed record RunOutcome(string Title, bool Succeeded, string Summary, string Cost, IReadOnlyList<string> Usage)
{
    private const string succeeded = "succeeded";

    /// <summary>
    /// Describes the end of a run.
    /// </summary>
    /// <param name="result">How the run ended, as the service reported it.</param>
    /// <returns>The outcome.</returns>
    public static RunOutcome Of(ResultInfo result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var title = $"{Wording.Words(result.Status)} after {Wording.Count(result.Iterations, "iteration")}";

        if (result.Usage is not { } usage)
        {
            return new(title, result.Status == succeeded, result.Summary, "Unknown", ["The agent reported no usage."]);
        }

        var cost = usage.Cost is { } value
            ? string.Create(CultureInfo.InvariantCulture, $"{value:0.####} {usage.Currency}")
            : "Unknown: the settings give no price for the model";

        return new(
            title,
            result.Status == succeeded,
            result.Summary,
            cost,
            [
                $"{Wording.Count(usage.ModelCalls, "model call")}, {usage.ModelRetries.ToString(CultureInfo.InvariantCulture)} retried",
                $"{Wording.Count(usage.PromptTokens, "prompt token")} and {Wording.Count(usage.CompletionTokens, "completion token")}{(usage.TokensEstimated ? " (estimated)" : string.Empty)}",
                $"{Wording.Count(usage.ToolCalls, "tool call")}, {Wording.Count(usage.Commands, "command")}",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{usage.DurationSeconds:0.0} s in all: model {usage.ModelSeconds:0.0} s, tools {usage.ToolSeconds:0.0} s, commands {usage.CommandSeconds:0.0} s"),
            ]);
    }
}
