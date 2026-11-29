using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Receives the execution log of an agent run.
/// </summary>
public interface IAgentLogger
{
    /// <summary>
    /// Records an event.
    /// </summary>
    /// <param name="agentEvent">The event to record.</param>
    void Log(AgentEvent agentEvent);
}
