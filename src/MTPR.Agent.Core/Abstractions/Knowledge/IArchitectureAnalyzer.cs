using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// Describes the structure of a workspace.
/// </summary>
public interface IArchitectureAnalyzer
{
    /// <summary>
    /// Describes the projects and the namespaces of the workspace as they are now.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>The projects in dependency order and the namespaces.</returns>
    Task<ArchitectureOverview> AnalyzeAsync(CancellationToken cancellationToken);
}
