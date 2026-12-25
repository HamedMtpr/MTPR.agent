using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions;

/// <summary>
/// Asks the user to approve an action that changes the development environment.
/// </summary>
public interface IApprovalService
{
    /// <summary>
    /// Requests approval for an action.
    /// </summary>
    /// <param name="action">Short name of the action, for example the tool name.</param>
    /// <param name="details">Description of what the action will do.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns><see langword="true"/> when the user approved the action.</returns>
    Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken);

    /// <summary>
    /// Requests approval for an action whose changes to files are known before it runs. The action makes exactly these changes or none.
    /// A host that shows only text does not have to implement this method: its user then reads the description alone.
    /// </summary>
    /// <param name="action">Short name of the action, for example the tool name.</param>
    /// <param name="details">Description of what the action will do.</param>
    /// <param name="changes">The changes that the action will make.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns><see langword="true"/> when the user approved the action.</returns>
    Task<bool> RequestApprovalAsync(
        string action,
        string details,
        IReadOnlyList<FileChange> changes,
        CancellationToken cancellationToken) =>
        RequestApprovalAsync(action, details, cancellationToken);
}
