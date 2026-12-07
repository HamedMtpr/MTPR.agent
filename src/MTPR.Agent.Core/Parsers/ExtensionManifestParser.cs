using System.Text.Json;
using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads <c>extension.json</c> manifests and rejects every manifest that is incomplete, ambiguous or written for another API version.
/// </summary>
public sealed partial class ExtensionManifestParser(IJsonSchemaValidator validator) : IExtensionManifestParser
{
    private static readonly JsonElement schema = JsonElement.Parse(
        """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "name": { "type": "string" },
            "version": { "type": "string" },
            "description": { "type": "string" },
            "apiVersion": { "type": "integer" },
            "assembly": { "type": "string" },
            "entryType": { "type": "string" },
            "configurationSchema": { "type": "object" }
          },
          "required": ["id", "name", "version", "apiVersion", "assembly", "entryType"],
          "additionalProperties": false
        }
        """);

    private static readonly JsonDocumentOptions documentOptions = new() { AllowDuplicateProperties = false };

    /// <inheritdoc />
    public ExtensionManifest Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var root = parseJson(json);
        var structure = validator.Validate(schema, root);

        if (!structure.IsValid)
        {
            throw invalid(structure.Errors);
        }

        var apiVersion = root.GetProperty("apiVersion");
        var manifest = new ExtensionManifest(
            root.GetProperty("id").GetString()!,
            root.GetProperty("name").GetString()!,
            root.GetProperty("version").GetString()!,
            root.TryGetProperty("description", out var description) ? description.GetString()! : string.Empty,
            apiVersion.TryGetInt32(out var number) ? number : 0,
            root.GetProperty("assembly").GetString()!,
            root.GetProperty("entryType").GetString()!,
            root.TryGetProperty("configurationSchema", out var configurationSchema) ? configurationSchema : null);
        var errors = findErrors(manifest, apiVersion.GetRawText()).ToList();

        return errors.Count == 0 ? manifest : throw invalid(errors);
    }

    private static JsonElement parseJson(string json)
    {
        try
        {
            return JsonElement.Parse(json, documentOptions);
        }
        catch (JsonException exception)
        {
            throw new ExtensionException($"The manifest is not valid JSON: {exception.Message}", exception);
        }
    }

    private static IEnumerable<string> findErrors(ExtensionManifest manifest, string apiVersion)
    {
        if (!ExtensionNameValidator.IsValidId(manifest.Id))
        {
            yield return $"$.id: must be lower-case words of letters and digits that are separated by single underscores and start with a letter, with at most {ExtensionNameValidator.MaxIdLength} characters.";
        }

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            yield return "$.name: must not be empty.";
        }

        if (!versionPattern().IsMatch(manifest.Version))
        {
            yield return "$.version: must be a semantic version such as 1.0.0.";
        }

        if (manifest.ApiVersion != ExtensionManifest.CurrentApiVersion)
        {
            yield return $"$.apiVersion: version {apiVersion} is not supported; this host supports version {ExtensionManifest.CurrentApiVersion}.";
        }

        if (string.IsNullOrWhiteSpace(manifest.Assembly))
        {
            yield return "$.assembly: must not be empty.";
        }

        if (string.IsNullOrWhiteSpace(manifest.EntryType))
        {
            yield return "$.entryType: must not be empty.";
        }
    }

    private static ExtensionException invalid(IEnumerable<string> errors) =>
        new($"The manifest is invalid: {string.Join(" ", errors)}");

    [GeneratedRegex(
        @"^(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex versionPattern();
}
