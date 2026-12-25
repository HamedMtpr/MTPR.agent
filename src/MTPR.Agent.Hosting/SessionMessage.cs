namespace MTPR.Agent.Hosting;

/// <summary>
/// Which message a run answers. A session has one conversation at a time, and numbers its conversations and the messages of each.
/// </summary>
/// <param name="Conversation">The number of the conversation in its session, from 1.</param>
/// <param name="Number">The number of the message in its conversation, from 1.</param>
public sealed record SessionMessage(int Conversation, int Number);
