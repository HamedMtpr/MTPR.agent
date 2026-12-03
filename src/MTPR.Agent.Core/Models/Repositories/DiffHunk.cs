namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents a single hunk (continuous block of changes) in a diff.
/// </summary>
/// <param name="OldStart">Starting line number in the old file.</param>
/// <param name="OldCount">Number of lines in the old file.</param>
/// <param name="NewStart">Starting line number in the new file.</param>
/// <param name="NewCount">Number of lines in the new file.</param>
/// <param name="Lines">The actual diff lines (context, additions, deletions).</param>
public sealed record DiffHunk(
    int OldStart,
    int OldCount,
    int NewStart,
    int NewCount,
    IReadOnlyList<DiffLine> Lines);
