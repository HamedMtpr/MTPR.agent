using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// One call of a provider as the store keeps it: the request, reduced to its conversation, and the answer.
/// </summary>
public sealed record Exchange
{
    /// <summary>
    /// Gets the number of the exchange in the store. A responder answers a request by this number.
    /// </summary>
    public long Id { get; init; }

    /// <summary>
    /// Gets the name of the run that the exchange belongs to.
    /// </summary>
    public string Run { get; init; } = string.Empty;

    /// <summary>
    /// Gets the position of the exchange in its run, starting with 1.
    /// </summary>
    public int Sequence { get; init; }

    /// <summary>
    /// Gets the name of the provider that the request was sent to.
    /// </summary>
    public string Provider { get; init; } = string.Empty;

    /// <summary>
    /// Gets the model that the request names.
    /// </summary>
    public string Model { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the request asks for a streamed answer.
    /// </summary>
    public bool Streamed { get; init; }

    /// <summary>
    /// Gets the state of the exchange, one of <see cref="ExchangeStates"/>.
    /// </summary>
    public string State { get; init; } = string.Empty;

    /// <summary>
    /// Gets the position of the earlier exchange of the run whose conversation this request continues;
    /// <see langword="null"/> when the request starts a conversation.
    /// </summary>
    public int? Extends { get; init; }

    /// <summary>
    /// Gets the messages that the request adds to the conversation of the exchange that it extends: the whole conversation
    /// when it extends none, and no message when the same request was sent again.
    /// </summary>
    public IReadOnlyList<ConversationMessage> Added { get; init; } = [];

    /// <summary>
    /// Gets the whole conversation of the request; <see langword="null"/> in a list of exchanges, which carries only what each one adds.
    /// </summary>
    public IReadOnlyList<ConversationMessage>? Messages { get; init; }

    /// <summary>
    /// Gets the number of messages of the whole conversation.
    /// </summary>
    public int MessageCount { get; init; }

    /// <summary>
    /// Gets the hash of the whole conversation. Two requests with the same hash carry the same messages.
    /// </summary>
    public string ConversationHash { get; init; } = string.Empty;

    /// <summary>
    /// Gets the settings of the request: its body in the form of the protocol, without the conversation.
    /// </summary>
    public JsonElement Parameters { get; init; }

    /// <summary>
    /// Gets the answer; <see langword="null"/> while the request waits.
    /// </summary>
    public SimulatedAnswer? Answer { get; init; }

    /// <summary>
    /// Gets where the answer comes from, one of <see cref="AnswerSources"/>.
    /// </summary>
    public string? AnsweredBy { get; init; }

    /// <summary>
    /// Gets what the simulator has to say about the exchange, for example how a request differs from the recording.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// Gets a value indicating whether the request departs from the recording that the run replays.
    /// </summary>
    public bool Departed { get; init; }

    /// <summary>
    /// Gets the estimated tokens of the request, as the simulator reports them to the caller.
    /// </summary>
    public int PromptTokens { get; init; }

    /// <summary>
    /// Gets the estimated tokens of the text that was delivered.
    /// </summary>
    public int CompletionTokens { get; init; }

    /// <summary>
    /// Gets when the request arrived.
    /// </summary>
    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>
    /// Gets when the request got its answer.
    /// </summary>
    public DateTimeOffset? AnsweredAt { get; init; }

    /// <summary>
    /// Gets the key of the run in the store.
    /// </summary>
    [JsonIgnore]
    internal long RunId { get; init; }
}
