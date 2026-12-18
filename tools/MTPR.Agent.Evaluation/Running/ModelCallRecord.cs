namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// A model call as the audit log of a run records it.
/// </summary>
/// <param name="Purpose">What the call was for, such as <c>agent</c> or <c>review</c>; <see langword="null"/> when the log does not say.</param>
/// <param name="PromptTokens">The tokens that were sent.</param>
/// <param name="CompletionTokens">The tokens that the model generated.</param>
/// <param name="CachedPromptTokens">The prompt tokens that the service read from its cache; <see langword="null"/> when it did not report them.</param>
/// <param name="ReasoningTokens">The completion tokens of the reasoning of the model; <see langword="null"/> when the service did not report them.</param>
internal sealed record ModelCallRecord(string? Purpose, int PromptTokens, int CompletionTokens, int? CachedPromptTokens, int? ReasoningTokens);
