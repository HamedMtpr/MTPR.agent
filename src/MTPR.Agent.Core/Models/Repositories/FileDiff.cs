namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents changes to a single file in a git diff.
/// </summary>
/// <param name="Path">The file path relative to repository root.</param>
/// <param name="ChangeType">The type of change (Added, Modified, Deleted, Renamed).</param>
/// <param name="OldPath">The original path for renamed files, null otherwise.</param>
/// <param name="AddedLines">Number of lines added.</param>
/// <param name="DeletedLines">Number of lines deleted.</param>
/// <param name="Hunks">The diff hunks showing actual changes.</param>
public sealed record FileDiff(
    string Path,
    FileChangeType ChangeType,
    string? OldPath,
    int AddedLines,
    int DeletedLines,
    IReadOnlyList<DiffHunk> Hunks);
