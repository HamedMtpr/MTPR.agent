using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Shows the user which extension asks for approval. An extension cannot remove this attribution.
/// </summary>
internal sealed class ExtensionApprovalService(IApprovalService inner, string extensionId) : IApprovalService
{
    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken) =>
        inner.RequestApprovalAsync(action, attribute(details), cancellationToken);

    public Task<bool> RequestApprovalAsync(
        string action,
        string details,
        IReadOnlyList<FileChange> changes,
        CancellationToken cancellationToken) =>
        inner.RequestApprovalAsync(action, attribute(details), changes, cancellationToken);

    private string attribute(string details) => $"Extension '{extensionId}': {details}";
}
