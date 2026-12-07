using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Collects change content without access to review findings.
/// </summary>
public interface IReviewChangeInputCollector
{
    /// <summary>
    /// Collects and verifies a stable set of changes.
    /// </summary>
    /// <param name="workspaceRoot">Workspace containing the changes.</param>
    /// <param name="cancellationToken">Token used to cancel collection.</param>
    /// <returns>Change content for a separate reviewer.</returns>
    Task<ReviewChangeInput> CollectAsync(string workspaceRoot, CancellationToken cancellationToken);
}
