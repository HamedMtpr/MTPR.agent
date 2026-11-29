using MTPR.Agent.Core.Abstractions.Agents;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Default immutable implementation of <see cref="IAgentTask"/>.
/// </summary>
/// <param name="Description">Natural-language description of the task.</param>
public sealed record AgentTask(string Description) : IAgentTask;
