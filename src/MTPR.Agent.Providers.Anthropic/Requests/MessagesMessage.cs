using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Anthropic.Requests;

/// <summary>
/// One conversation message of a Messages API call.
/// </summary>
internal sealed class MessagesMessage
{
    /// <summary>
    /// Gets or sets the role name (<c>user</c> or <c>assistant</c>).
    /// </summary>
    [JsonPropertyName("role")]
    public required string Role { get; init; }

    /// <summary>
    /// Gets or sets the content: a text, or a list of <see cref="MessagesBlock"/> for a message with calls of tools or their results.
    /// </summary>
    [JsonPropertyName("content")]
    public required object Content { get; init; }
}
