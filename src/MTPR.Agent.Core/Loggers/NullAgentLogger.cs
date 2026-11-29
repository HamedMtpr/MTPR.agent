using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Loggers;

/// <summary>
/// Logger that discards every event.
/// </summary>
public sealed class NullAgentLogger : IAgentLogger
{
    /// <summary>
    /// Gets the shared instance.
    /// </summary>
    public static NullAgentLogger Instance { get; } = new();

    /// <inheritdoc />
    public void Log(AgentEvent agentEvent)
    {
    }
}
