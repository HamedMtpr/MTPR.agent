namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// What Git knows about the changes of a task since its first change.
/// </summary>
/// <param name="Branch">The current branch; <c>HEAD</c> when no branch is checked out.</param>
/// <param name="Commits">The commits since the start of the task as 'hash subject', the latest first.</param>
/// <param name="Files">The changed files with what happened to them, such as 'modified'.</param>
/// <param name="Statistics">The numbers of changed files, insertions and deletions as Git words them; empty when nothing is tracked.</param>
/// <param name="UncommittedFiles">The number of files with changes that are not committed.</param>
internal sealed record PullRequestFacts(
    string Branch,
    IReadOnlyList<string> Commits,
    IReadOnlyList<(string Path, string Change)> Files,
    string Statistics,
    int UncommittedFiles);
