using System.Globalization;
using System.IO.Enumeration;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.Presentation;

/// <summary>
/// Reads the settings of the runs as the service keeps them, a JSON object with the names that the settings have in the files of the agent,
/// and writes the changes of single settings in the same form. The changes name nothing but what the user changes, and the service keeps
/// everything else as it is: what the application does not know, and what another client changed meanwhile.
/// </summary>
internal static class SettingsJson
{
    private const string pricing = "pricing";
    private const string models = "models";
    private const string inputPrice = "inputPerMillionTokens";
    private const string outputPrice = "outputPerMillionTokens";

    /// <summary>
    /// Reads a text.
    /// </summary>
    /// <param name="settings">The settings; <see langword="null"/> when they cannot be used.</param>
    /// <param name="path">The names that lead to the setting.</param>
    /// <returns>The text, or <see langword="null"/> when the settings hold none there.</returns>
    public static string? TextOf(JsonObject? settings, params ReadOnlySpan<string> path) =>
        find(settings, path) is { } node && node.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;

    /// <summary>
    /// Reads a number.
    /// </summary>
    /// <param name="settings">The settings; <see langword="null"/> when they cannot be used.</param>
    /// <param name="path">The names that lead to the setting.</param>
    /// <returns>The number, or <see langword="null"/> when the settings hold none there.</returns>
    public static decimal? NumberOf(JsonObject? settings, params ReadOnlySpan<string> path) => numberIn(find(settings, path));

    /// <summary>
    /// Adds a setting to the changes that the service gets.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="value">The new value, or <see langword="null"/> to remove the setting.</param>
    /// <param name="path">The names that lead to the setting.</param>
    public static void Change(JsonObject changes, JsonNode? value, params ReadOnlySpan<string> path)
    {
        var section = changes;

        foreach (var name in path[..^1])
        {
            if (section[name] is not JsonObject next)
            {
                next = [];
                section[name] = next;
            }

            section = next;
        }

        section[path[^1]] = value;
    }

    /// <summary>
    /// Gets the currency of the prices and of the costs.
    /// </summary>
    /// <param name="settings">The settings; <see langword="null"/> when they cannot be used.</param>
    /// <returns>The currency; the one that the agent takes when the settings name none.</returns>
    public static string CurrencyOf(JsonObject? settings) => TextOf(settings, pricing, "currency") ?? "USD";

    /// <summary>
    /// Finds the price of a model in the same way as the agent: the one under its name, or else the one under the longest name with
    /// a <c>*</c> that describes it. The agent does not tell names apart by the case of their letters, and of two spellings the last one counts.
    /// </summary>
    /// <param name="settings">The settings; <see langword="null"/> when they cannot be used.</param>
    /// <param name="model">The name of the model.</param>
    /// <returns>The price of a million tokens of the requests and of the answers, or <see langword="null"/> when none is known.</returns>
    public static (decimal Input, decimal Output)? PriceOf(JsonObject? settings, string model)
    {
        Dictionary<string, JsonNode?> prices = new(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, entry) in pricesIn(settings))
        {
            prices[name] = entry;
        }

        if (!prices.TryGetValue(model, out var price))
        {
            price = prices
                .Where(entry => FileSystemName.MatchesSimpleExpression(entry.Key, model, ignoreCase: true))
                .OrderByDescending(entry => entry.Key.Length)
                .Select(entry => entry.Value)
                .FirstOrDefault();
        }

        return numberIn(find(price, inputPrice)) is { } input && numberIn(find(price, outputPrice)) is { } output ? (input, output) : null;
    }

    /// <summary>
    /// Adds the price of a model to the changes that the service gets.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="known">The changes that the service has already. The price of the model goes from them, however its name is written there.</param>
    /// <param name="model">The name of the model.</param>
    /// <param name="price">The price of a million tokens of the requests and of the answers, or <see langword="null"/> to remove it.</param>
    public static void ChangePrice(JsonObject changes, JsonObject known, string model, (decimal Input, decimal Output)? price)
    {
        foreach (var (name, _) in pricesIn(known))
        {
            if (string.Equals(name, model, StringComparison.OrdinalIgnoreCase))
            {
                Change(changes, null, pricing, models, name);
            }
        }

        if (price is { } value)
        {
            Change(changes, new JsonObject { [inputPrice] = value.Input, [outputPrice] = value.Output }, pricing, models, model);
        }
    }

    private static JsonObject pricesIn(JsonObject? settings) => find(settings, pricing, models) as JsonObject ?? [];

    private static JsonNode? find(JsonNode? node, params ReadOnlySpan<string> path)
    {
        foreach (var name in path)
        {
            node = (node as JsonObject)?[name];
        }

        return node;
    }

    private static decimal? numberIn(JsonNode? node) =>
        node?.GetValueKind() == JsonValueKind.Number
        && decimal.TryParse(node.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
