using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Auditing;

/// <summary>
/// An audit log that keeps nothing, for a host that does not need one.
/// </summary>
public sealed class NullAuditLog : IAuditLog
{
    /// <summary>
    /// Gets the shared instance.
    /// </summary>
    public static NullAuditLog Instance { get; } = new();

    /// <inheritdoc />
    public void Write(AuditEntry entry)
    {
    }
}
