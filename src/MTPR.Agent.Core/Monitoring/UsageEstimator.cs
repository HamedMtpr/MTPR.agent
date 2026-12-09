using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Estimates the tokens of a model call from the length of its text, for a provider that reports no usage.
/// The estimate keeps the limits working; it is not what the provider charges.
/// </summary>
internal static class UsageEstimator
{
    private const int charactersPerToken = 4;

    public static TokenUsage Estimate(LanguageModelRequest request, int completionCharacters) =>
        new(tokensOf(request.Messages.Sum(message => message.Content.Length)), tokensOf(completionCharacters));

    private static int tokensOf(int characters) => (characters + charactersPerToken - 1) / charactersPerToken;
}
