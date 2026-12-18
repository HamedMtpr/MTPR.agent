using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// Reads the fields of a request body and rejects a field that has another form than the protocols document.
/// </summary>
internal static class RequestJson
{
    private const int invalidRequest = 400;

    private static readonly JsonElement emptyObject = JsonElement.Parse("{}");

    /// <returns>The body as a JSON object.</returns>
    public static JsonElement Body(string text)
    {
        JsonElement body;

        try
        {
            body = JsonElement.Parse(text);
        }
        catch (JsonException)
        {
            throw new ProtocolRejection(invalidRequest, "The body of the request is not JSON.");
        }

        return Object(body, "The body of the request");
    }

    /// <returns>The value, which is a JSON object.</returns>
    public static JsonElement Object(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object
            ? value
            : throw new ProtocolRejection(invalidRequest, $"{name} must be a JSON object.");

    /// <returns>The object of an optional field; an object without fields when the field is missing.</returns>
    public static JsonElement Section(JsonElement parent, string name) => OptionalSection(parent, name) ?? emptyObject;

    /// <returns>The object of an optional field, or <see langword="null"/> when the field is missing.</returns>
    public static JsonElement? OptionalSection(JsonElement parent, string name) =>
        has(parent, name, out var value) ? Object(value, $"The field '{name}'") : null;

    /// <returns>The text of a required field, which is not empty.</returns>
    public static string Text(JsonElement parent, string name)
    {
        var text = Content(parent, name);

        return text.Length > 0 ? text : throw new ProtocolRejection(invalidRequest, $"The field '{name}' must not be empty.");
    }

    /// <returns>The text of a required field, which can be empty.</returns>
    public static string Content(JsonElement parent, string name) =>
        OptionalContent(parent, name) ?? throw new ProtocolRejection(invalidRequest, $"The field '{name}' is required.");

    /// <returns>The text of an optional field, or <see langword="null"/> when the field is missing.</returns>
    public static string? OptionalContent(JsonElement parent, string name)
    {
        if (!has(parent, name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : throw new ProtocolRejection(invalidRequest, $"The field '{name}' must be a string. The simulator reads text only.");
    }

    /// <returns>The items of an optional list, or <see langword="null"/> when the field is missing or the list is empty.</returns>
    public static IReadOnlyList<JsonElement>? OptionalList(JsonElement parent, string name)
    {
        if (!has(parent, name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Array
            ? value.GetArrayLength() == 0 ? null : [.. value.EnumerateArray()]
            : throw new ProtocolRejection(invalidRequest, $"The field '{name}' must be a list.");
    }

    /// <returns>The tools that a request offers in the native form of its protocol; none when it offers none.</returns>
    public static IReadOnlyList<OfferedTool> Tools(JsonElement body)
    {
        if (OptionalList(body, "tools") is not { } items)
        {
            return [];
        }

        if (items.Any(item => item.ValueKind != JsonValueKind.Object))
        {
            throw new ProtocolRejection(invalidRequest, "Every item of the field 'tools' must be a JSON object.");
        }

        var tools = OfferedTool.From(body);

        return tools.All(tool => tool.Name.Length > 0)
            ? tools
            : throw new ProtocolRejection(invalidRequest, "Every tool of the field 'tools' needs a name.");
    }

    /// <returns>The items of a required list, which is not empty.</returns>
    public static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        has(parent, name, out var value) && value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0
            ? value.EnumerateArray()
            : throw new ProtocolRejection(invalidRequest, $"The field '{name}' must be a list that is not empty.");

    /// <returns>The number of an optional field, or <see langword="null"/> when the field is missing.</returns>
    public static double? Number(JsonElement parent, string name, double minimum, double maximum)
    {
        if (!has(parent, name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.GetDouble() >= minimum && value.GetDouble() <= maximum
            ? value.GetDouble()
            : throw new ProtocolRejection(
                invalidRequest,
                string.Create(CultureInfo.InvariantCulture, $"The field '{name}' must be a number from {minimum} to {maximum}."));
    }

    /// <returns>The whole number of an optional field, which is greater than zero, or <see langword="null"/> when the field is missing.</returns>
    public static int? Positive(JsonElement parent, string name)
    {
        if (!has(parent, name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number > 0
            ? number
            : throw new ProtocolRejection(invalidRequest, $"The field '{name}' must be a whole number greater than zero.");
    }

    /// <returns>The value of an optional field that is true or false; false when the field is missing.</returns>
    public static bool Flag(JsonElement parent, string name)
    {
        if (!has(parent, name, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new ProtocolRejection(invalidRequest, $"The field '{name}' must be true or false."),
        };
    }

    /// <returns>The body as JSON without the named fields: the settings of a request without its conversation.</returns>
    public static string Without(JsonElement body, params string[] names)
    {
        JsonObject parameters = new();

        foreach (var property in body.EnumerateObject())
        {
            if (!names.Contains(property.Name))
            {
                parameters[property.Name] = JsonNode.Parse(property.Value.GetRawText());
            }
        }

        return parameters.ToJsonString();
    }

    // A field that is null counts as missing, as the services read it.
    private static bool has(JsonElement parent, string name, out JsonElement value) =>
        parent.TryGetProperty(name, out value) && value.ValueKind != JsonValueKind.Null;
}
