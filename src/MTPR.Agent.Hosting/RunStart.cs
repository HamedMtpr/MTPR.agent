using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Configuration;

namespace MTPR.Agent.Hosting;

/// <summary>
/// What a session starts a run with.
/// </summary>
/// <param name="Id">The identifier of the run, unique in its session.</param>
/// <param name="Task">What the run works on.</param>
/// <param name="Model">The model that answers the agent; <see langword="null"/> for a workflow, which calls no model.</param>
/// <param name="Client">The client that starts the run.</param>
/// <param name="Configuration">The settings that the run works with.</param>
internal sealed record RunStart(string Id, SessionTask Task, ILanguageModel? Model, string Client, AgentConfiguration Configuration)
{
    /// <summary>
    /// Gets the settings that the session has of its own, which are part of the configuration; empty when it has none.
    /// </summary>
    public required JsonObject OwnSettings { get; init; }

    /// <summary>
    /// Gets the message that the run answers; <see langword="null"/> for a run that is not part of a conversation.
    /// </summary>
    public ConversationMessage? Message { get; init; }
}
