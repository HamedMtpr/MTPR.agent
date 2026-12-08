namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// One project of the workspace together with the projects it depends on and the projects that depend on it.
/// </summary>
/// <param name="Path">The project file path relative to the workspace root, using '/' separators.</param>
/// <param name="Name">The project name without extension.</param>
/// <param name="IsTestProject">Whether the project contains tests.</param>
/// <param name="OutputType">The output type, such as <c>Exe</c> or <c>Library</c>.</param>
/// <param name="TargetFrameworks">The target framework monikers.</param>
/// <param name="Layer">
/// The distance to the projects without project dependencies: 0 for such a project, otherwise one more than the highest layer it depends on.
/// It is -1 for a project that is part of a dependency cycle or depends on one.
/// </param>
/// <param name="Dependencies">The paths of the projects that this project references directly.</param>
/// <param name="Dependents">The paths of the projects that reference this project directly.</param>
/// <param name="TransitiveDependencies">The paths of all projects that this project needs, directly or through other projects.</param>
/// <param name="TransitiveDependents">The paths of all projects that are affected when this project changes.</param>
/// <param name="MissingReferences">The referenced project files that were not found in the workspace.</param>
/// <param name="Packages">The names of the referenced NuGet packages.</param>
public sealed record ProjectDependencies(
    string Path,
    string Name,
    bool IsTestProject,
    string OutputType,
    IReadOnlyList<string> TargetFrameworks,
    int Layer,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> Dependents,
    IReadOnlyList<string> TransitiveDependencies,
    IReadOnlyList<string> TransitiveDependents,
    IReadOnlyList<string> MissingReferences,
    IReadOnlyList<string> Packages);
