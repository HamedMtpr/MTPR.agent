namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Change content collected independently of review findings.
/// </summary>
/// <param name="StagedDiff">Git index changes relative to HEAD.</param>
/// <param name="WorkingTreeDiff">Tracked working-tree changes relative to the index.</param>
/// <param name="UntrackedFiles">Contents of untracked, non-ignored files.</param>
/// <param name="CommittedDiff">Changes committed since the task baseline.</param>
public sealed record ReviewChangeInput(
    string StagedDiff,
    string WorkingTreeDiff,
    IReadOnlyList<UntrackedReviewFile> UntrackedFiles,
    string CommittedDiff = "");

/// <summary>
/// An untracked file included in review input.
/// </summary>
/// <param name="Path">Path relative to the workspace.</param>
/// <param name="Base64Content">Exact file bytes encoded as Base64.</param>
public sealed record UntrackedReviewFile(string Path, string Base64Content);
