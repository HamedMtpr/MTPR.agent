using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class SpyAgentLogger : IAgentLogger
{
    public List<AgentEvent> Events { get; } = [];

    public void Log(AgentEvent agentEvent)
    {
        Events.Add(agentEvent);
    }
}
