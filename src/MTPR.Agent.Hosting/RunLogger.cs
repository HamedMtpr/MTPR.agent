using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Receives what the agent reports during a run, and adds it to the events of the session.
/// </summary>
/// <param name="log">The events of the session.</param>
/// <param name="run">The run.</param>
internal sealed class RunLogger(SessionEventLog log, string run) : IAgentLogger
{
    /// <inheritdoc />
    public void Log(AgentEvent agentEvent)
    {
        ArgumentNullException.ThrowIfNull(agentEvent);

        log.Append((sequence, time) => new AgentProgressEvent(sequence, time, run, agentEvent));
    }
}
