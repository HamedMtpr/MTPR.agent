using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// Reads settings in the way in which the agent reads them from a file: the names keep the case of their letters, and none comes twice in
/// a section. The names in every other message are read in any case, and an object that is read like that can hold only one of two names that
/// differ in nothing but their case, such as the names of two models.
/// </summary>
internal sealed class SettingsConverter : JsonConverter<JsonObject>
{
    private static readonly JsonSerializerOptions unique = new() { AllowDuplicateProperties = false };

    /// <inheritdoc />
    public override JsonObject? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // The JSON is read before the object is made of it: an object refuses a name that comes twice with an exception that is none of the JSON.
        var settings = JsonSerializer.Deserialize<JsonElement>(ref reader, unique);

        return settings.Deserialize<JsonObject>();
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, JsonObject value, JsonSerializerOptions options) => value.WriteTo(writer, options);
}
