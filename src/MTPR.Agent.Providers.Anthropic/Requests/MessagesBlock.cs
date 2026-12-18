using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Anthropic.Requests;

/// <summary>
/// One content block of a message: a text, a call of a tool that the model made, or the result of such a call.
/// </summary>
internal sealed class MessagesBlock
{
    /// <summary>
    /// Gets or sets the type of the block: <c>text</c>, <c>tool_use</c> or <c>tool_result</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>
    /// Gets or sets the text of a <c>text</c> block.
    /// </summary>
    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; init; }

    /// <summary>
    /// Gets or sets the identifier of a <c>tool_use</c> block.
    /// </summary>
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; init; }

    /// <summary>
    /// Gets or sets the name of the tool of a <c>tool_use</c> block.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets or sets the arguments of a <c>tool_use</c> block, which are a JSON object.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Input { get; init; }

    /// <summary>
    /// Gets or sets the call that a <c>tool_result</c> block answers.
    /// </summary>
    [JsonPropertyName("tool_use_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ToolUseId { get; init; }

    /// <summary>
    /// Gets or sets what the call of a <c>tool_result</c> block returned.
    /// </summary>
    [JsonPropertyName("content")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Content { get; init; }

    /// <summary>
    /// Gets or sets whether the call of a <c>tool_result</c> block did not succeed. Omitted for a call that succeeded.
    /// </summary>
    [JsonPropertyName("is_error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsError { get; init; }
}
