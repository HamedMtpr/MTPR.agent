using MTPR.Agent.Core.Models.Monitoring;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// A single entry of the agent execution log.
/// </summary>
/// <param name="Kind">Kind of the event.</param>
/// <param name="Iteration">Iteration of the loop in which the event happened, or 0 before the first one.</param>
/// <param name="Message">Human-readable description of the event.</param>
public sealed record AgentEvent(AgentEventKind Kind, int Iteration, string Message)
{
    /// <summary>
    /// Gets what the run counted up to this event. It is <see langword="null"/> when the event did not pass the monitor of a run:
    /// a run without production options has none, and the extensions and the knowledge of a workspace report what they do by themselves.
    /// </summary>
    public RunCounts? Counts { get; init; }

    /// <summary>
    /// Gets the tool call that the event is about; <see langword="null"/> for an event that is about no call.
    /// </summary>
    public ToolCallReport? Call { get; init; }
}
