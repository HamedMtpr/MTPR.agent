namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// A solution file found in the repository.
/// </summary>
/// <param name="Path">The solution file path relative to the repository root, using '/' separators.</param>
/// <param name="Projects">The project paths relative to the repository root.</param>
public sealed record SolutionInfo(string Path, IReadOnlyList<string> Projects);
