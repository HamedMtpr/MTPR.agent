namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Outcome of an agent run.
/// </summary>
/// <param name="Status">Final status of the run.</param>
/// <param name="Summary">Human-readable summary of the run.</param>
/// <param name="Iterations">Number of loop iterations the run used.</param>
public sealed record AgentResult(AgentStatus Status, string Summary, int Iterations = 0);
