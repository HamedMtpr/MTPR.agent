using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Hosting;

/// <summary>
/// The agent reported what it does: a model call, a tool call, a warning, a limit, and the like.
/// </summary>
/// <param name="Sequence">The number of the event in its session.</param>
/// <param name="Time">When the agent reported it.</param>
/// <param name="Run">The run.</param>
/// <param name="Event">What the agent reported.</param>
public sealed record AgentProgressEvent(long Sequence, DateTimeOffset Time, string Run, AgentEvent Event)
    : SessionEvent(Sequence, Time, Run);
