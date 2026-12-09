using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// Writes a text as the list of its lines, so that a change of one line of a recording is one changed line of its file.
/// A text that is written as one string is read as well.
/// </summary>
internal sealed class TextLinesConverter : JsonConverter<string>
{
    /// <inheritdoc />
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString()!;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("A text is a string or the list of its lines.");
        }

        List<string> lines = [];

        reader.Read();

        while (reader.TokenType == JsonTokenType.String)
        {
            lines.Add(reader.GetString()!);
            reader.Read();
        }

        if (reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("A line of a text is a string.");
        }

        return string.Join('\n', lines);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();

        foreach (var line in value.Split('\n'))
        {
            writer.WriteStringValue(line);
        }

        writer.WriteEndArray();
    }
}
