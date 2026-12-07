namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// The structure of a workspace: its projects in dependency order and its namespaces.
/// </summary>
/// <param name="Projects">The projects, dependencies before their dependents.</param>
/// <param name="Namespaces">The namespaces that declare types, in ordinal order.</param>
/// <param name="Cycle">The names of the projects of one dependency cycle; empty when there is none.</param>
public sealed record ArchitectureOverview(
    IReadOnlyList<ProjectArchitecture> Projects,
    IReadOnlyList<NamespaceSummary> Namespaces,
    IReadOnlyList<string> Cycle);
