using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Analyzes code changes to identify quality issues, coverage gaps, and potential problems.
/// </summary>
public interface ICodeReviewer
{
    /// <summary>
    /// Reviews the changes recorded in the session.
    /// </summary>
    /// <param name="session">The session containing the changes to review.</param>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <param name="cancellationToken">Token used to cancel the review.</param>
    /// <returns>A report describing the issues found.</returns>
    Task<ReviewReport> ReviewAsync(CodingSession session, string workspaceRoot, CancellationToken cancellationToken);
}
