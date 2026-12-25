namespace MTPR.Agent.Core.Conversations;

/// <summary>
/// The files of a workspace that are not as they are in a commit, at one moment.
/// </summary>
/// <param name="Commit">The commit that the workspace is compared with.</param>
/// <param name="Files">
/// What identifies the content of every file that differs from the commit or is not part of it, by its path relative to the workspace.
/// </param>
internal sealed record WorkspaceState(string Commit, IReadOnlyDictionary<string, string> Files)
{
    /// <summary>
    /// Finds the files that changed since an earlier state of the same commit. A file that only one of the states names was as in the commit
    /// at the other moment, so it changed as well. What was committed in the meantime did not change by that.
    /// </summary>
    /// <param name="earlier">The earlier state, compared with the same commit.</param>
    /// <returns>The paths, in the order of their names.</returns>
    public IReadOnlyList<string> ChangedSince(WorkspaceState earlier) =>
        [.. Files.Keys
            .Union(earlier.Files.Keys, StringComparer.Ordinal)
            .Where(path => Files.GetValueOrDefault(path) != earlier.Files.GetValueOrDefault(path))
            .Order(StringComparer.Ordinal)];
}
