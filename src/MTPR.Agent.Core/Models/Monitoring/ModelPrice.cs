namespace MTPR.Agent.Core.Models.Monitoring;

/// <summary>
/// The price of a model.
/// </summary>
/// <param name="InputPerMillionTokens">The price of a million tokens that are sent to the model.</param>
/// <param name="OutputPerMillionTokens">The price of a million tokens that the model generates.</param>
public sealed record ModelPrice(decimal InputPerMillionTokens, decimal OutputPerMillionTokens)
{
    /// <summary>
    /// Calculates the price of the tokens of model calls.
    /// </summary>
    /// <param name="promptTokens">The tokens that were sent to the model.</param>
    /// <param name="completionTokens">The tokens that the model generated.</param>
    /// <returns>The price of the tokens.</returns>
    public decimal CostOf(long promptTokens, long completionTokens) =>
        ((promptTokens * InputPerMillionTokens) + (completionTokens * OutputPerMillionTokens)) / 1_000_000m;
}
