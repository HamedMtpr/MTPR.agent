using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Reads the git state of a directory.
/// </summary>
public interface IGitAnalyzer
{
    /// <summary>
    /// Reads the branch, working tree state and recent commits.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>The git state, or <see cref="GitInfo.NotRepository"/>.</returns>
    Task<GitInfo> AnalyzeAsync(string root, CancellationToken cancellationToken);
}
