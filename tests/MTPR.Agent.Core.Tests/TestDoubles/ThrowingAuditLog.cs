using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// An audit log whose disk is full. It refuses every entry, or the ones that a test names, and keeps the others in memory.
/// </summary>
public sealed class ThrowingAuditLog(Func<AuditEntry, bool>? fails = null) : IAuditLog
{
    /// <summary>
    /// Gets the entries that the log took.
    /// </summary>
    public List<AuditEntry> Entries { get; } = [];

    public IEnumerable<string> Kinds => Entries.Select(entry => entry.Kind);

    /// <summary>
    /// Creates a log that refuses the first entry of a kind and takes every other one, as a disk does that is full only for a moment.
    /// </summary>
    public static ThrowingAuditLog AtTheFirst(string kind)
    {
        var refused = false;

        return new(entry =>
        {
            if (refused || entry.Kind != kind)
            {
                return false;
            }

            refused = true;

            return true;
        });
    }

    public void Write(AuditEntry entry)
    {
        if (fails is null || fails(entry))
        {
            throw new IOException("The audit log cannot be written.");
        }

        Entries.Add(entry);
    }

    public AuditEntry Only(string kind) => Entries.Single(entry => entry.Kind == kind);
}
