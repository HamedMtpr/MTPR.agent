namespace MTPR.Agent.Core.Models.Monitoring;

/// <summary>
/// What the calls of one model used during a run.
/// </summary>
/// <param name="Model">The identifier of the model.</param>
/// <param name="Calls">The number of calls that the model answered.</param>
/// <param name="PromptTokens">The tokens that were sent to the model.</param>
/// <param name="CompletionTokens">The tokens that the model generated.</param>
/// <param name="Estimated">Whether a provider reported no usage for a call, so that its tokens were estimated from the length of the text.</param>
/// <param name="Cost">The price of the tokens, or <see langword="null"/> when no price is known for the model.</param>
public sealed record ModelUsage(
    string Model,
    int Calls,
    long PromptTokens,
    long CompletionTokens,
    bool Estimated,
    decimal? Cost)
{
    /// <summary>
    /// Gets the sum of the prompt and the completion tokens.
    /// </summary>
    public long TotalTokens => PromptTokens + CompletionTokens;
}
