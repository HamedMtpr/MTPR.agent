using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Applies secondary heuristics and evidence scoring to review findings.
/// </summary>
public interface IIndependentReviewValidator
{
    /// <summary>
    /// Applies secondary heuristics and evidence scoring without asserting reviewer independence.
    /// </summary>
    /// <param name="initialIssues">Issues detected in the first pass.</param>
    /// <param name="session">The coding session being reviewed.</param>
    /// <param name="workspaceRoot">The workspace root directory.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Validated issues with updated confidence scores.</returns>
    Task<List<ReviewIssue>> ValidateAsync(
        List<ReviewIssue> initialIssues,
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken);
}
