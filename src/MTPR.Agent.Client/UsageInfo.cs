namespace MTPR.Agent.Client;

/// <summary>
/// What a run used, as the agent reported it.
/// </summary>
/// <param name="DurationSeconds">How long the run took, from its first call of the model or of a tool.</param>
/// <param name="ModelSeconds">How long the calls of the model took together, with the waits between their attempts.</param>
/// <param name="ToolSeconds">How long the calls of tools took together.</param>
/// <param name="CommandSeconds">How long the commands that the tools started took together.</param>
/// <param name="ModelCalls">The calls of the model.</param>
/// <param name="ModelRetries">The calls of the model that were repeated after a failure.</param>
/// <param name="PromptTokens">The tokens of the requests.</param>
/// <param name="CompletionTokens">The tokens of the answers.</param>
/// <param name="TokensEstimated">Whether the tokens are estimated, because the service of the provider reported none.</param>
/// <param name="Cost">The cost; <see langword="null"/> when the settings give no price for the model.</param>
/// <param name="Currency">The currency of the cost.</param>
/// <param name="ToolCalls">The calls of tools, with the calls that were not let through.</param>
/// <param name="Commands">The commands that the tools started.</param>
public sealed record UsageInfo(
    double DurationSeconds,
    double ModelSeconds,
    double ToolSeconds,
    double CommandSeconds,
    int ModelCalls,
    int ModelRetries,
    long PromptTokens,
    long CompletionTokens,
    bool TokensEstimated,
    decimal? Cost,
    string Currency,
    int ToolCalls,
    int Commands);
