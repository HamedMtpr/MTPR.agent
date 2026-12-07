using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Performs independent validation of review results through multi-pass analysis.
/// </summary>
public interface IIndependentReviewValidator
{
    /// <summary>
    /// Validates review issues independently through multiple analysis passes.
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
