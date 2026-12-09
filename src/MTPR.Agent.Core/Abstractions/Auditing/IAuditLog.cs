using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Abstractions.Auditing;

/// <summary>
/// Keeps the record of what the agent did, so that it can be examined later.
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// Adds an entry to the log. The entry is kept before the call returns.
    /// </summary>
    /// <param name="entry">What happened.</param>
    /// <exception cref="IOException">The entry could not be kept. A run that cannot be audited does not go on.</exception>
    void Write(AuditEntry entry);
}
