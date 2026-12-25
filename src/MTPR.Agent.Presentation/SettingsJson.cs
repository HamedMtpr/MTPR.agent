using System.Globalization;
using System.IO.Enumeration;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.Presentation;

/// <summary>
/// Reads and changes the settings of the runs as the service keeps them: a JSON object with the names that the settings have in the files
/// of the agent. What the application does not know in it stays as it is.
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
    /// Changes a setting. A section that is empty afterwards goes as well, so that nothing is left of a setting that is removed.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="value">The new value, or <see langword="null"/> to remove the setting.</param>
    /// <param name="path">The names that lead to the setting.</param>
    public static void Change(JsonObject settings, JsonNode? value, params ReadOnlySpan<string> path)
    {
        var name = path[0];

        if (path.Length > 1)
        {
            var section = settings[name] as JsonObject ?? [];

            Change(section, value, path[1..]);
            value = section.Count > 0 ? section : null;
        }

        settings.Remove(name);

        if (value is not null)
        {
            settings[name] = value;
        }
    }

    /// <summary>
    /// Gets the currency of the prices and of the costs.
    /// </summary>
    /// <param name="settings">The settings; <see langword="null"/> when they cannot be used.</param>
    /// <returns>The currency; the one that the agent takes when the settings name none.</returns>
    public static string CurrencyOf(JsonObject? settings) => TextOf(settings, pricing, "currency") ?? "USD";

    /// <summary>
    /// Finds the price of a model in the same way as the agent: the one under its name, or else the one under the longest name with
    /// a <c>*</c> that describes it.
    /// </summary>
    /// <param name="settings">The settings; <see langword="null"/> when they cannot be used.</param>
    /// <param name="model">The name of the model.</param>
    /// <returns>The price of a million tokens of the requests and of the answers, or <see langword="null"/> when none is known.</returns>
    public static (decimal Input, decimal Output)? PriceOf(JsonObject? settings, string model)
    {
        if (find(settings, pricing, models) is not JsonObject prices)
        {
            return null;
        }

        var price = prices
            .Where(entry => FileSystemName.MatchesSimpleExpression(entry.Key, model, ignoreCase: true))
            .OrderByDescending(entry => string.Equals(entry.Key, model, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(entry => entry.Key.Length)
            .Select(entry => entry.Value as JsonObject)
            .FirstOrDefault();

        return price is not null && numberIn(price[inputPrice]) is { } input && numberIn(price[outputPrice]) is { } output ? (input, output) : null;
    }

    /// <summary>
    /// Changes the price of a model.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="model">The name of the model. The agent does not tell names apart by the case of their letters.</param>
    /// <param name="price">The price of a million tokens of the requests and of the answers, or <see langword="null"/> to remove it.</param>
    public static void ChangePrice(JsonObject settings, string model, (decimal Input, decimal Output)? price)
    {
        if (find(settings, pricing, models) is JsonObject prices)
        {
            var others = prices.Select(entry => entry.Key).Where(name => string.Equals(name, model, StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var other in others)
            {
                Change(settings, null, pricing, models, other);
            }
        }

        if (price is { } known)
        {
            Change(settings, new JsonObject { [inputPrice] = known.Input, [outputPrice] = known.Output }, pricing, models, model);
        }
    }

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
