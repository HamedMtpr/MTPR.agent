using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Anthropic.Responses;

/// <summary>
/// Token usage reported by Anthropic. The input tokens leave out the tokens that were read from the cache or written to it.
/// </summary>
internal sealed class MessagesUsage
{
    /// <summary>
    /// Gets or sets the input token count.
    /// </summary>
    [JsonPropertyName("input_tokens")]
    public int InputTokens { get; init; }

    /// <summary>
    /// Gets or sets the output token count.
    /// </summary>
    [JsonPropertyName("output_tokens")]
    public int OutputTokens { get; init; }

    /// <summary>
    /// Gets or sets the input tokens that were written to the cache, when the service reports them.
    /// </summary>
    [JsonPropertyName("cache_creation_input_tokens")]
    public int? CacheCreationInputTokens { get; init; }

    /// <summary>
    /// Gets or sets the input tokens that were read from the cache, when the service reports them.
    /// </summary>
    [JsonPropertyName("cache_read_input_tokens")]
    public int? CacheReadInputTokens { get; init; }
}
