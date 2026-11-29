namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// A single entry of the agent execution log.
/// </summary>
/// <param name="Kind">Kind of the event.</param>
/// <param name="Iteration">Iteration of the loop in which the event happened, or 0 before the first one.</param>
/// <param name="Message">Human-readable description of the event.</param>
public sealed record AgentEvent(AgentEventKind Kind, int Iteration, string Message);
