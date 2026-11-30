namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// State of the git repository that contains the analyzed directory.
/// </summary>
/// <param name="IsRepository">Whether the directory is inside a git repository.</param>
/// <param name="Branch">The current branch, empty when HEAD is detached.</param>
/// <param name="IsClean">Whether the working tree has no changes.</param>
/// <param name="RecentCommits">The latest commits as one-line summaries.</param>
public sealed record GitInfo(
    bool IsRepository,
    string Branch,
    bool IsClean,
    IReadOnlyList<string> RecentCommits)
{
    /// <summary>
    /// Gets the value used when the directory is not a git repository or git is unavailable.
    /// </summary>
    public static GitInfo NotRepository { get; } = new(false, string.Empty, true, []);
}
