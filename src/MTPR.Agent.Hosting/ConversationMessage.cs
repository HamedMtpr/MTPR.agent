using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Hosting;

/// <summary>
/// A message of a conversation, with the conversation that the run which answers it goes on with.
/// </summary>
/// <param name="Conversation">What the messages before it left; a new conversation for the first message.</param>
/// <param name="Position">Which message it is.</param>
internal sealed record ConversationMessage(AgentConversation Conversation, SessionMessage Position)
{
    /// <summary>
    /// Creates the first message of a conversation.
    /// </summary>
    /// <param name="conversation">The number of the conversation in its session.</param>
    /// <returns>The message.</returns>
    public static ConversationMessage First(int conversation) => new(new(), new(conversation, 1));

    /// <summary>
    /// Creates the message that follows in the conversation.
    /// </summary>
    /// <returns>The message.</returns>
    public ConversationMessage Next() => this with { Position = Position with { Number = Position.Number + 1 } };
}
