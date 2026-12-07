using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Analyzes git diffs to extract detailed change information.
/// </summary>
public interface IGitDiffAnalyzer
{
    /// <summary>
    /// Analyzes the git diff for uncommitted changes or between commits.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="baseCommit">The base commit to compare against, or null for working tree changes.</param>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>A list of file diffs with detailed change information.</returns>
    Task<IReadOnlyList<FileDiff>> AnalyzeDiffAsync(
        string root,
        string? baseCommit,
        CancellationToken cancellationToken);
}
