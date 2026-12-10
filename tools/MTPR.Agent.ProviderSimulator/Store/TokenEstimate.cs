namespace MTPR.Agent.ProviderSimulator.Store;

/// <summary>
/// Estimates tokens from the length of a text. The simulator reports the estimate as the usage of a call,
/// so that the limits and the report of the agent work as with a provider. It is not what a provider charges.
/// </summary>
internal static class TokenEstimate
{
    /// <summary>
    /// The number of characters that count as one token.
    /// </summary>
    public const int CharactersPerToken = 4;

    /// <returns>The tokens of a text with the given number of characters, rounded up.</returns>
    public static int Of(int characters) => (characters + CharactersPerToken - 1) / CharactersPerToken;
}
