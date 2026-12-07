using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>Reviews task requirements, changes and verification evidence in a separate context.</summary>
public interface ISubstantiveReviewer
{
    /// <summary>Returns independently identified issues or fails when review cannot be completed.</summary>
    Task<IReadOnlyList<ReviewIssue>> ReviewAsync(string requirements,
        ReviewChangeInput changes,
        string verificationEvidence,
        CancellationToken cancellationToken);
}
