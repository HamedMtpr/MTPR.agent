namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// The place of one project in the architecture of the workspace.
/// </summary>
/// <param name="Name">The project name without extension.</param>
/// <param name="Path">The project file path relative to the workspace root, using '/' separators.</param>
/// <param name="Kind">The role of the project: <c>library</c>, <c>executable</c> or <c>test</c>.</param>
/// <param name="TargetFrameworks">The target framework monikers.</param>
/// <param name="Layer">The layer of the project in the dependency graph; -1 when the project cannot be ordered.</param>
/// <param name="Dependencies">The names of the projects that this project references directly.</param>
/// <param name="Packages">The names of the referenced NuGet packages.</param>
public sealed record ProjectArchitecture(
    string Name,
    string Path,
    string Kind,
    IReadOnlyList<string> TargetFrameworks,
    int Layer,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> Packages);
