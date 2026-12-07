using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// Reads the project references of a workspace as a graph.
/// </summary>
public interface IDependencyGraphAnalyzer
{
    /// <summary>
    /// Builds the dependency graph of the projects as they are now.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>The projects with their dependencies and dependents.</returns>
    Task<DependencyGraph> AnalyzeAsync(CancellationToken cancellationToken);
}
