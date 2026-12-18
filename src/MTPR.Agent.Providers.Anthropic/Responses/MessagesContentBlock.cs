using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Anthropic.Responses;

/// <summary>
/// One content block of a Messages API response, also the block that a streamed <c>content_block_start</c> event opens.
/// </summary>
internal sealed class MessagesContentBlock
{
    /// <summary>
    /// Gets or sets the block type, such as <c>text</c> or <c>tool_use</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>
    /// Gets or sets the text of a <c>text</c> block.
    /// </summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>
    /// Gets or sets the identifier of a <c>tool_use</c> block.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>
    /// Gets or sets the name of the tool of a <c>tool_use</c> block.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>
    /// Gets or sets the arguments of a <c>tool_use</c> block.
    /// </summary>
    [JsonPropertyName("input")]
    public JsonElement? Input { get; init; }
}
