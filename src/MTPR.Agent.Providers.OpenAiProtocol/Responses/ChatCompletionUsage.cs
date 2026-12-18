using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.OpenAiProtocol.Responses;

/// <summary>
/// Token usage reported by the provider.
/// </summary>
internal sealed class ChatCompletionUsage
{
    /// <summary>
    /// Gets or sets the prompt token count.
    /// </summary>
    [JsonPropertyName("prompt_tokens")]
    public int PromptTokens { get; init; }

    /// <summary>
    /// Gets or sets the completion token count.
    /// </summary>
    [JsonPropertyName("completion_tokens")]
    public int CompletionTokens { get; init; }

    /// <summary>
    /// Gets or sets the details of the prompt tokens, when the service reports them.
    /// </summary>
    [JsonPropertyName("prompt_tokens_details")]
    public PromptTokensDetails? PromptTokensDetails { get; init; }

    /// <summary>
    /// Gets or sets the details of the completion tokens, when the service reports them.
    /// </summary>
    [JsonPropertyName("completion_tokens_details")]
    public CompletionTokensDetails? CompletionTokensDetails { get; init; }
}

/// <summary>
/// The details of the prompt tokens.
/// </summary>
internal sealed class PromptTokensDetails
{
    /// <summary>
    /// Gets or sets the prompt tokens that the service read from its cache.
    /// </summary>
    [JsonPropertyName("cached_tokens")]
    public int? CachedTokens { get; init; }
}

/// <summary>
/// The details of the completion tokens.
/// </summary>
internal sealed class CompletionTokensDetails
{
    /// <summary>
    /// Gets or sets the completion tokens that the model spent on its reasoning.
    /// </summary>
    [JsonPropertyName("reasoning_tokens")]
    public int? ReasoningTokens { get; init; }
}
