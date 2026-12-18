using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Recordings;

/// <summary>
/// One exchange of a recording: what the request added to the conversation, and the answer.
/// An exchange without messages is one answer of a script: the request that it answers is not compared with anything.
/// </summary>
public sealed record RecordedExchange
{
    /// <summary>
    /// Gets the name of the provider that the request was sent to.
    /// </summary>
    public string? Provider { get; init; }

    /// <summary>
    /// Gets the model that the request named.
    /// </summary>
    public string? Model { get; init; }

    /// <summary>
    /// Gets a value indicating whether the request asked for a streamed answer.
    /// </summary>
    public bool Streamed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the request offered tools in the native form of its protocol, so that the calls of its answer went back
    /// as calls of the protocol. It says in which form the run called the tools, also when the run ended before the first result went back.
    /// </summary>
    public bool OfferedTools { get; init; }

    /// <summary>
    /// Gets the position of the earlier exchange of the recording whose conversation the request continues, starting with 1.
    /// </summary>
    public int? Extends { get; init; }

    /// <summary>
    /// Gets the messages that the request adds to the conversation of the exchange that it extends.
    /// </summary>
    public IReadOnlyList<ConversationMessage> Added { get; init; } = [];

    /// <summary>
    /// Gets the answer.
    /// </summary>
    public SimulatedAnswer? Answer { get; init; }
}
