using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Reads project files.
/// </summary>
public interface IProjectParser
{
    /// <summary>
    /// Reads an MSBuild project file.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="relativePath">The project path relative to the root.</param>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>The project metadata and references.</returns>
    Task<ProjectInfo> ParseAsync(string root, string relativePath, CancellationToken cancellationToken);
}
