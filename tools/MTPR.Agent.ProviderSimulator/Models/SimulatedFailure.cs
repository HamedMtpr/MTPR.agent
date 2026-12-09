using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// A failure that the simulator answers a call with, as a provider that is busy or broken does.
/// </summary>
public sealed record SimulatedFailure
{
    /// <summary>
    /// Gets how the call fails.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public FailureKind Kind { get; init; }

    /// <summary>
    /// Gets the HTTP status of a failure of the kind <see cref="FailureKind.Status"/>, from 400 to 599.
    /// </summary>
    public int? Status { get; init; }

    /// <summary>
    /// Gets the seconds that the provider asks to wait before the request is sent again. Each protocol says it in its own way.
    /// </summary>
    public int? RetryAfterSeconds { get; init; }

    /// <summary>
    /// Gets the message of the error; a message that fits the status when omitted.
    /// </summary>
    public string? Message { get; init; }

    /// <summary>
    /// Gets the number of chunks of the text that a stream delivers before it breaks; one when omitted.
    /// </summary>
    public int? AfterChunks { get; init; }
}
