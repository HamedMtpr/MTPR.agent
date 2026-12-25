namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// A message of a conversation with the agent, with the outcome of the run that answered it.
/// </summary>
/// <param name="Request">What the user wrote.</param>
/// <param name="Answer">The final answer of the agent, or, when the run ended without one, why it ended.</param>
/// <param name="Status">How the run ended.</param>
/// <param name="ChangedPaths">
/// The files that the run changed, relative to the workspace and without repetition; an empty entry means a change whose location is unknown.
/// </param>
public sealed record ConversationTurn(string Request, string Answer, AgentStatus Status, IReadOnlyList<string> ChangedPaths);
