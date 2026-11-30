namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// The types declared in a C# source file.
/// </summary>
/// <param name="Path">The file path relative to the repository root, using '/' separators.</param>
/// <param name="Types">The declared types.</param>
public sealed record SourceFileSummary(string Path, IReadOnlyList<TypeSummary> Types);
