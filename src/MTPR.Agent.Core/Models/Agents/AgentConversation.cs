using MTPR.Agent.Core.Conversations;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// A conversation with the agent: the messages of a user that belong together, each of them answered by one run. A host keeps one instance
/// for a conversation and creates a runner with it for every message, one after the other: the runs of a conversation never overlap.
/// </summary>
public sealed class AgentConversation
{
    /// <summary>
    /// Gets the messages that were answered, in order.
    /// </summary>
    public IReadOnlyList<ConversationTurn> Turns { get; private set; } = [];

    /// <summary>
    /// Gets or sets which service answers, in words that the host chooses, such as the name and the address of a provider. A host sets it before
    /// it creates the runner of a message. The messages of one service are not sent to another one as they are: when the service changes,
    /// the conversation goes on with a digest of its earlier messages.
    /// </summary>
    public string Service { get; set; } = string.Empty;

    /// <summary>
    /// Gets what the last message left; <see langword="null"/> before the first message was answered.
    /// </summary>
    internal KeptConversation? Kept { get; private set; }

    /// <summary>
    /// Adds a message that was answered.
    /// </summary>
    internal void Add(ConversationTurn turn, KeptConversation kept)
    {
        Turns = [.. Turns, turn];
        Kept = kept;
    }
}
