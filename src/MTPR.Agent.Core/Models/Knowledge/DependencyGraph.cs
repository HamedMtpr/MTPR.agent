namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// The project references of a workspace as a graph.
/// </summary>
/// <param name="Projects">The projects in build order: dependencies before their dependents. Projects that cannot be ordered come last.</param>
/// <param name="Cycle">
/// The paths of the projects of one dependency cycle, starting and ending with the same project; empty when the references contain no cycle.
/// </param>
public sealed record DependencyGraph(IReadOnlyList<ProjectDependencies> Projects, IReadOnlyList<string> Cycle);
