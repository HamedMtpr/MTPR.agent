using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Shows the user which extension asks for approval. An extension cannot remove this attribution.
/// </summary>
internal sealed class ExtensionApprovalService(IApprovalService inner, string extensionId) : IApprovalService
{
    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken) =>
        inner.RequestApprovalAsync(action, $"Extension '{extensionId}': {details}", cancellationToken);
}
