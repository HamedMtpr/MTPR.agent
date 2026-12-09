using System.Globalization;

namespace MTPR.Agent.Core.Models.Monitoring;

/// <summary>
/// What a runner used, and where its time went.
/// </summary>
/// <param name="Duration">The time since the runner called the model or a tool for the first time.</param>
/// <param name="ModelCalls">The number of model calls that were answered.</param>
/// <param name="ModelRetries">The number of times a failed model call was tried again.</param>
/// <param name="ModelDuration">The time that the model calls took together, including the waits between attempts.</param>
/// <param name="PromptTokens">The tokens that were sent to the models.</param>
/// <param name="CompletionTokens">The tokens that the models generated.</param>
/// <param name="Cost">The price of the tokens, or <see langword="null"/> when no price is known for a model that was called.</param>
/// <param name="Currency">The currency of the prices.</param>
/// <param name="ToolCalls">The number of tool calls, including the calls that were denied.</param>
/// <param name="ToolDuration">The time that the tool calls took together.</param>
/// <param name="Commands">The number of external commands that were started.</param>
/// <param name="CommandDuration">The time that the commands took together.</param>
/// <param name="Models">The usage of every model that was called, in the order of the first call.</param>
/// <param name="Tools">The calls of every tool that was called, in the order of the first call.</param>
public sealed record RunReport(
    TimeSpan Duration,
    int ModelCalls,
    int ModelRetries,
    TimeSpan ModelDuration,
    long PromptTokens,
    long CompletionTokens,
    decimal? Cost,
    string Currency,
    int ToolCalls,
    TimeSpan ToolDuration,
    int Commands,
    TimeSpan CommandDuration,
    IReadOnlyList<ModelUsage> Models,
    IReadOnlyList<ToolUsage> Tools)
{
    /// <summary>
    /// Gets the sum of the prompt and the completion tokens.
    /// </summary>
    public long TotalTokens => PromptTokens + CompletionTokens;

    /// <summary>
    /// Gets a value indicating whether a provider reported no usage for a call, so that tokens were estimated.
    /// </summary>
    public bool TokensAreEstimated => Models.Any(model => model.Estimated);

    /// <summary>
    /// Describes the report in one line for the execution log.
    /// </summary>
    /// <returns>The calls, the tokens, the cost and the durations of the run.</returns>
    public string Describe()
    {
        var tokens = TokensAreEstimated ? "tokens (estimated)" : "tokens";
        var cost = Cost is { } value
            ? string.Create(CultureInfo.InvariantCulture, $"{value:0.####} {Currency}")
            : "unknown cost";

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ModelCalls} model call(s), {PromptTokens} + {CompletionTokens} {tokens}, {cost}; {ToolCalls} tool call(s), {Commands} command(s);"
            + $" {seconds(Duration)} s in total, {seconds(ModelDuration)} s in the model, {seconds(ToolDuration)} s in tools.");
    }

    private static string seconds(TimeSpan duration) =>
        duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
}
