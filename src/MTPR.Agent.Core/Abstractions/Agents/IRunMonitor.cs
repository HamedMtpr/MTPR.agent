using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Follows what a runner uses while it works, and reports it when a run ends.
/// </summary>
public interface IRunMonitor
{
    /// <summary>
    /// Gets why the first entry that is missing in the audit log of the runner could not be written; <see langword="null"/> while the log has
    /// every entry. A run whose log lacks an entry has not succeeded, whatever it reached.
    /// </summary>
    Exception? AuditFailure { get; }

    /// <summary>
    /// Records the end of a run.
    /// </summary>
    /// <param name="result">The outcome of the run.</param>
    /// <returns>What the runner used up to now, and where its time went.</returns>
    RunReport Complete(AgentResult result);
}
