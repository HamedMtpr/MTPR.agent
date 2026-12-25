using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Conversations;

/// <summary>
/// What a message of a conversation leaves for the next one.
/// </summary>
/// <param name="State">The state of its run, with everything that was said to the model and by it.</param>
/// <param name="Start">The position of the message in the conversation of the state: the steps of its run follow it.</param>
/// <param name="Identity">Which service and model answered, and in which form of the tool calls.</param>
/// <param name="Workspace">The changed files as the run left them; <see langword="null"/> when they are not known.</param>
/// <param name="Verified">
/// The content of the changed files that a message of the conversation verified, by their paths, as far as they still have it.
/// </param>
internal sealed record KeptConversation(
    AgentExecutionState State,
    int Start,
    string Identity,
    WorkspaceState? Workspace,
    IReadOnlyDictionary<string, string> Verified);
