using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The answer of a call that succeeds, as a protocol writes it.
/// </summary>
/// <param name="ExchangeId">The number of the exchange, which the identifier of the answer is made of.</param>
/// <param name="Text">The text of the model, after the token limit of the request was applied, and without the calls of tools of a request that offers them.</param>
/// <param name="Finish">Why the text ends.</param>
/// <param name="PromptTokens">The estimated tokens of the request.</param>
/// <param name="CompletionTokens">The estimated tokens of the text.</param>
/// <param name="Created">When the answer was created, in seconds of the Unix time.</param>
internal sealed record Completion(
    long ExchangeId,
    string Text,
    AnswerFinish Finish,
    int PromptTokens,
    int CompletionTokens,
    long Created)
{
    /// <summary>
    /// Gets the calls of tools of the answer, in the order of the text; none for a request that offers no tools.
    /// </summary>
    public IReadOnlyList<CompletionCall> Calls { get; init; } = [];
}
