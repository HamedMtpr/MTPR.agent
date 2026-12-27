using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Abstractions.Auditing;

/// <summary>
/// Keeps the record of what the agent did, so that it can be examined later.
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// Gets why the first entry that is missing in the log could not be kept; <see langword="null"/> while the log has every entry.
    /// A run looks here before each of its steps, so that an entry that somebody else wrote, such as the host of the run, counts as well.
    /// A log that does not remember its failures leaves this out: the run remembers the failures of its own entries.
    /// </summary>
    Exception? Failure => null;

    /// <summary>
    /// Adds an entry to the log. The entry is kept before the call returns.
    /// </summary>
    /// <param name="entry">What happened.</param>
    /// <exception cref="IOException">The entry could not be kept. A run that cannot be audited does not go on.</exception>
    void Write(AuditEntry entry);
}
