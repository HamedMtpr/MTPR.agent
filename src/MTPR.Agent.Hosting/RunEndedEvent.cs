using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Hosting;

/// <summary>
/// A run ended. Its session can start the next run.
/// </summary>
/// <param name="Sequence">The number of the event in its session.</param>
/// <param name="Time">When the run ended.</param>
/// <param name="Run">The run.</param>
/// <param name="Result">How the run ended, with its summary and, where the agent reported one, its usage.</param>
public sealed record RunEndedEvent(long Sequence, DateTimeOffset Time, string Run, AgentResult Result)
    : SessionEvent(Sequence, Time, Run);
