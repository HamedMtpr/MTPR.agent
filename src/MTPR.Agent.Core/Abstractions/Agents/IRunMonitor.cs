using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Follows what a runner uses while it works, and reports it when a run ends.
/// </summary>
public interface IRunMonitor
{
    /// <summary>
    /// Records the end of a run.
    /// </summary>
    /// <param name="result">The outcome of the run.</param>
    /// <returns>What the runner used up to now, and where its time went.</returns>
    RunReport Complete(AgentResult result);
}
