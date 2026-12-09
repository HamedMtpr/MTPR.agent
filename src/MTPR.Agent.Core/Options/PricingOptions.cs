using System.IO.Enumeration;
using MTPR.Agent.Core.Models.Monitoring;

namespace MTPR.Agent.Core.Options;

/// <summary>
/// The prices of the models, from which the cost of a run is calculated. The agent knows no prices by itself.
/// </summary>
public sealed class PricingOptions
{
    /// <summary>
    /// The currency of the prices when none is given.
    /// </summary>
    public const string DefaultCurrency = "USD";

    /// <summary>
    /// Gets the options without any price.
    /// </summary>
    public static PricingOptions None { get; } = new();

    /// <summary>
    /// Gets the prices by model identifier. An identifier can end with <c>*</c> to stand for every model with that beginning.
    /// </summary>
    public IReadOnlyDictionary<string, ModelPrice> Models { get; }

    /// <summary>
    /// Gets the currency of the prices.
    /// </summary>
    public string Currency { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="models">The prices by model identifier. An identifier can end with <c>*</c>.</param>
    /// <param name="currency">The currency of the prices.</param>
    public PricingOptions(IReadOnlyDictionary<string, ModelPrice>? models = null, string currency = DefaultCurrency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        Dictionary<string, ModelPrice> prices = new(StringComparer.OrdinalIgnoreCase);

        foreach (var (model, price) in models ?? new Dictionary<string, ModelPrice>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(model, nameof(models));
            ArgumentNullException.ThrowIfNull(price, nameof(models));
            ArgumentOutOfRangeException.ThrowIfNegative(price.InputPerMillionTokens, nameof(models));
            ArgumentOutOfRangeException.ThrowIfNegative(price.OutputPerMillionTokens, nameof(models));

            prices[model] = price;
        }

        Models = prices;
        Currency = currency;
    }

    /// <summary>
    /// Finds the price of a model: the price under its identifier, or else the price under the longest identifier with <c>*</c> that describes it.
    /// </summary>
    /// <param name="model">The identifier of the model.</param>
    /// <returns>The price, or <see langword="null"/> when none is known.</returns>
    public ModelPrice? Find(string model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (Models.TryGetValue(model, out var exact))
        {
            return exact;
        }

        return Models
            .Where(entry => FileSystemName.MatchesSimpleExpression(entry.Key, model, ignoreCase: true))
            .OrderByDescending(entry => entry.Key.Length)
            .Select(entry => entry.Value)
            .FirstOrDefault();
    }
}
