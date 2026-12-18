using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Anthropic.Requests;

/// <summary>
/// A tool that the model may call: its name, what it does, and the JSON schema of its arguments.
/// </summary>
internal sealed class MessagesTool
{
    /// <summary>
    /// Gets or sets the name of the tool.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets or sets what the tool does.
    /// </summary>
    [JsonPropertyName("description")]
    public required string Description { get; init; }

    /// <summary>
    /// Gets or sets the JSON schema of the arguments.
    /// </summary>
    [JsonPropertyName("input_schema")]
    public required JsonElement InputSchema { get; init; }
}
