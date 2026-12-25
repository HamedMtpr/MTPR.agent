using System.Globalization;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// How a run ended, in words for the user: its status, the answer of the agent, the files that it changed, and what it used and cost.
/// </summary>
/// <param name="Title">The status of the run, such as <c>Succeeded</c> or <c>Resource limit reached</c>.</param>
/// <param name="Succeeded">Whether the agent ended the run as succeeded.</param>
/// <param name="Summary">The final answer of the agent, or why the run ended without one.</param>
/// <param name="Cost">The cost of the run, or why it is not known.</param>
/// <param name="Usage">What the run used, one line for each kind of use.</param>
public sealed record RunOutcome(string Title, bool Succeeded, string Summary, string Cost, IReadOnlyList<string> Usage)
{
    private const string succeeded = "succeeded";
    private const int mostChangedFiles = 50;

    /// <summary>
    /// Gets how many files the answer to a message changed, such as <c>2 files changed</c>; empty for a task that is no message,
    /// because the service does not say it then.
    /// </summary>
    public string Changes { get; private init; } = string.Empty;

    /// <summary>
    /// Gets the files that the answer to a message changed, one line for each. A long list is cut, and says so in its last line.
    /// </summary>
    public IReadOnlyList<string> ChangedFiles { get; private init; } = [];

    /// <summary>
    /// Describes the end of a run.
    /// </summary>
    /// <param name="result">How the run ended, as the service reported it.</param>
    /// <returns>The outcome.</returns>
    public static RunOutcome Of(ResultInfo result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return new(
            $"{Wording.Words(result.Status)} after {Wording.Count(result.Iterations, "iteration")}",
            result.Status == succeeded,
            result.Summary,
            costOf(result.Usage),
            usageOf(result.Usage))
        {
            Changes = changesOf(result.ChangedFiles),
            ChangedFiles = linesOf(result.ChangedFiles ?? []),
        };
    }

    private static string costOf(UsageInfo? usage) =>
        usage switch
        {
            null => "Unknown",
            { Cost: { } cost } => Wording.CostOf(cost, usage.Currency),
            _ => "Unknown: the settings give no price for the model",
        };

    private static IReadOnlyList<string> usageOf(UsageInfo? usage) =>
        usage is null
            ? ["The agent reported no usage."]
            :
            [
                $"{Wording.Count(usage.ModelCalls, "model call")}, {usage.ModelRetries.ToString(CultureInfo.InvariantCulture)} retried",
                $"{Wording.Count(usage.PromptTokens, "prompt token")} and {Wording.Count(usage.CompletionTokens, "completion token")}{(usage.TokensEstimated ? " (estimated)" : string.Empty)}",
                $"{Wording.Count(usage.ToolCalls, "tool call")}, {Wording.Count(usage.Commands, "command")}",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{usage.DurationSeconds:0.0} s in all: model {usage.ModelSeconds:0.0} s, tools {usage.ToolSeconds:0.0} s, commands {usage.CommandSeconds:0.0} s"),
            ];

    private static string changesOf(IReadOnlyList<string>? files) =>
        files switch
        {
            null => string.Empty,
            [] => "No file changed",
            _ => $"{Wording.Count(files.Count, "file")} changed",
        };

    private static List<string> linesOf(IReadOnlyList<string> files)
    {
        // The agent knows that a command changed something and not always where.
        List<string> lines = [.. files.Take(mostChangedFiles).Select(file => file.Length > 0 ? file : "a file whose path is not known")];

        if (files.Count > mostChangedFiles)
        {
            lines.Add($"and {Wording.Count(files.Count - mostChangedFiles, "more changed file")}");
        }

        return lines;
    }
}
