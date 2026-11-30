namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Structured understanding of a .NET repository.
/// </summary>
/// <param name="Root">The absolute repository root.</param>
/// <param name="Solutions">The solutions found.</param>
/// <param name="Projects">The projects found.</param>
/// <param name="SourceTree">The shape of the file tree.</param>
/// <param name="Git">The git state.</param>
/// <param name="SourceFiles">The analyzed C# source files, limited by the analysis options.</param>
public sealed record RepositoryInfo(
    string Root,
    IReadOnlyList<SolutionInfo> Solutions,
    IReadOnlyList<ProjectInfo> Projects,
    SourceTreeInfo SourceTree,
    GitInfo Git,
    IReadOnlyList<SourceFileSummary> SourceFiles);
