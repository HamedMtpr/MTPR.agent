using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Builds a structured understanding of a .NET repository.
/// </summary>
public interface IRepositoryAnalyzer
{
    /// <summary>
    /// Analyzes the repository at a directory.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>The repository description.</returns>
    Task<RepositoryInfo> AnalyzeAsync(string root, CancellationToken cancellationToken);
}
