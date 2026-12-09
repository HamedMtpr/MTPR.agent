using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Keeps the audit entries in memory, so that a test can look at them.
/// </summary>
public sealed class RecordingAuditLog : IAuditLog
{
    public List<AuditEntry> Entries { get; } = [];

    public IEnumerable<string> Kinds => Entries.Select(entry => entry.Kind);

    public void Write(AuditEntry entry)
    {
        lock (Entries)
        {
            Entries.Add(entry);
        }
    }

    public AuditEntry Only(string kind) => Entries.Single(entry => entry.Kind == kind);

    public IReadOnlyList<AuditEntry> Of(string kind) => [.. Entries.Where(entry => entry.Kind == kind)];
}
