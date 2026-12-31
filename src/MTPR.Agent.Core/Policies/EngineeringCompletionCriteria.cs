using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Adds the evidence that the kind of an engineering task needs to other completion criteria:
/// a bug must have been reproduced by a test that passes now, a refactoring must keep the tests that passed before,
/// a feature must finish its plan, and so on. A host can also require a prepared pull request.
/// </summary>
/// <param name="inner">The criteria that every coding task has to meet.</param>
/// <param name="requirePullRequest">Whether a pull request must have been prepared for the current changes.</param>
/// <param name="workspaceRoot">
/// The workspace whose file system decides whether the targets of two test runs are one project. Without it, two targets whose letters differ
/// in case are two.
/// </param>
public sealed class EngineeringCompletionCriteria(
    ICompletionCriteria inner,
    bool requirePullRequest = false,
    string? workspaceRoot = null) : ICompletionCriteria
{
    private const string missingPullRequest =
        "No pull request is prepared for the current changes. Call prepare_pull_request after the last test run and the review.";

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetUnmetAsync(CodingSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);

        List<string> unmet = [.. await inner.GetUnmetAsync(session, cancellationToken), .. EngineeringEvidence.FindMissing(session, workspaceRoot)];

        if (requirePullRequest && session.PullRequest is null)
        {
            unmet.Add(missingPullRequest);
        }

        return unmet;
    }
}
