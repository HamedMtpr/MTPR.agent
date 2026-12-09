using MTPR.Agent.Core.Models.Monitoring;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Outcome of an agent run.
/// </summary>
/// <param name="Status">Final status of the run.</param>
/// <param name="Summary">Human-readable summary of the run.</param>
/// <param name="Iterations">Number of loop iterations the run used.</param>
/// <param name="Report">
/// What the runner used and where its time went, when the host asked for the agent to be monitored; otherwise <see langword="null"/>.
/// </param>
public sealed record AgentResult(AgentStatus Status, string Summary, int Iterations = 0, RunReport? Report = null);
