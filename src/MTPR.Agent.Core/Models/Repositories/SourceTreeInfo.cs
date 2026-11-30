namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Shape of the repository file tree.
/// </summary>
/// <param name="TotalFiles">The number of files, excluding ignored directories.</param>
/// <param name="FilesByExtension">The file count per lower-case extension.</param>
/// <param name="FilesByTopLevelDirectory">The file count per top-level directory.</param>
public sealed record SourceTreeInfo(
    int TotalFiles,
    IReadOnlyDictionary<string, int> FilesByExtension,
    IReadOnlyDictionary<string, int> FilesByTopLevelDirectory);
