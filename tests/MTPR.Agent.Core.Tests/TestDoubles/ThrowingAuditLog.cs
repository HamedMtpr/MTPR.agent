using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// An audit log whose disk is full.
/// </summary>
public sealed class ThrowingAuditLog(Func<AuditEntry, bool>? fails = null) : IAuditLog
{
    public void Write(AuditEntry entry)
    {
        if (fails is null || fails(entry))
        {
            throw new IOException("The audit log cannot be written.");
        }
    }
}
