using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Reads solution files.
/// </summary>
public interface ISolutionParser
{
    /// <summary>
    /// Reads a <c>.sln</c> or <c>.slnx</c> file.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="relativePath">The solution path relative to the root.</param>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>The solution and its project paths.</returns>
    Task<SolutionInfo> ParseAsync(string root, string relativePath, CancellationToken cancellationToken);
}
