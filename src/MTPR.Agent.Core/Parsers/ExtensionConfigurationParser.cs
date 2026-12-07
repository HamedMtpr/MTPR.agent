using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads the extension configuration of the user: which extensions are enabled and the settings of each one.
/// </summary>
public sealed class ExtensionConfigurationParser(IJsonSchemaValidator validator)
{
    private static readonly JsonElement schema = JsonElement.Parse(
        """
        {
          "type": "object",
          "properties": {
            "extensions": {
              "type": "object",
              "additionalProperties": {
                "type": "object",
                "properties": {
                  "enabled": { "type": "boolean" },
                  "settings": { "type": "object" }
                },
                "additionalProperties": false
              }
            }
          },
          "additionalProperties": false
        }
        """);

    private static readonly JsonDocumentOptions documentOptions = new() { AllowDuplicateProperties = false };

    /// <summary>
    /// Reads the content of a configuration file.
    /// </summary>
    /// <param name="json">The JSON text of the configuration.</param>
    /// <returns>The configuration of each listed extension, by extension identifier.</returns>
    /// <exception cref="ExtensionException">The configuration is not valid.</exception>
    public IReadOnlyDictionary<string, ExtensionConfiguration> Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var root = parseJson(json);
        var structure = validator.Validate(schema, root);

        if (!structure.IsValid)
        {
            throw new ExtensionException($"The extension configuration is invalid: {string.Join(" ", structure.Errors)}");
        }

        Dictionary<string, ExtensionConfiguration> configurations = new(StringComparer.Ordinal);

        if (root.TryGetProperty("extensions", out var extensions))
        {
            foreach (var extension in extensions.EnumerateObject())
            {
                configurations.Add(extension.Name, toConfiguration(extension.Value));
            }
        }

        return configurations;
    }

    private static JsonElement parseJson(string json)
    {
        try
        {
            return JsonElement.Parse(json, documentOptions);
        }
        catch (JsonException exception)
        {
            throw new ExtensionException($"The extension configuration is not valid JSON: {exception.Message}", exception);
        }
    }

    private static ExtensionConfiguration toConfiguration(JsonElement value) =>
        new(
            !value.TryGetProperty("enabled", out var enabled) || enabled.GetBoolean(),
            value.TryGetProperty("settings", out var settings) ? settings : ExtensionConfiguration.Default.Settings);
}
