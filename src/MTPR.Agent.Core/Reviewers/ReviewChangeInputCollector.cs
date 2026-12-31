using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Policies;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Reads staged, unstaged and untracked changes for an independent review.
/// </summary>
public sealed class ReviewChangeInputCollector(ICommandRunner commandRunner, CodingSession? session = null) : IReviewChangeInputCollector
{
    private const long maxUntrackedFileBytes = 4 * 1024 * 1024;

    // Git is told to give no warning about line endings, which would stand among the changes. For a file that has its committed content again
    // it warns only once, so the two captures of one state would differ.
    private static readonly string[] diff =
        ["-c", "core.safecrlf=false", "diff", "--binary", "--full-index", "--no-ext-diff", "--no-textconv", "--no-color", "--relative"];

    /// <inheritdoc />
    public async Task<ReviewChangeInput> CollectAsync(string workspaceRoot, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        var first = await captureAsync(workspaceRoot, cancellationToken);
        var second = await captureAsync(workspaceRoot, cancellationToken);
        if (first.StagedDiff != second.StagedDiff || first.WorkingTreeDiff != second.WorkingTreeDiff || first.CommittedDiff != second.CommittedDiff
            || !first.UntrackedFiles.SequenceEqual(second.UntrackedFiles))
        {
            throw new InvalidOperationException("Changes were modified while review input was collected.");
        }

        return first;
    }

    private async Task<ReviewChangeInput> captureAsync(string root, CancellationToken cancellationToken)
    {
        if (session is { ReviewBaseCommit: null or "", ChangedPaths.Count: > 0 })
        {
            throw new InvalidOperationException("The task's initial Git baseline is unavailable.");
        }

        if (session is not null)
        {
            foreach (var path in session.ChangedPaths)
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    throw new InvalidOperationException("A changed path is unknown.");
                }

                var ignored = await commandRunner.RunAsync("git", ["check-ignore", "-q", "--", path], root, cancellationToken);
                if (ignored.ExitCode == 0)
                {
                    throw new InvalidOperationException($"Changed path '{path}' is ignored by Git and cannot be reviewed.");
                }

                if (ignored.ExitCode != 1)
                {
                    throw new InvalidOperationException($"Git ignore check failed: {ignored.Output}");
                }
            }
        }

        var committed = session?.ReviewBaseCommit is { Length: > 0 } baseline
            ? await runGitAsync(root, [.. diff, baseline, "HEAD", "--"], cancellationToken)
            : string.Empty;
        var staged = await runGitAsync(root, [.. diff, "--cached"], cancellationToken);
        var working = await runGitAsync(root, diff, cancellationToken);
        var untracked = await runGitAsync(root, ["ls-files", "--others", "--exclude-standard", "-z"], cancellationToken);
        if (untracked.Length > 0 && untracked[^1] != '\0')
        {
            throw new InvalidOperationException("Git returned an invalid untracked file list.");
        }

        var policy = new WorkspacePathPolicy(root);
        var files = new List<UntrackedReviewFile>();
        foreach (var path in untracked.Split('\0', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal))
        {
            var fullPath = policy.Resolve(path);
            ensureRegularFile(root, fullPath);
            var info = new FileInfo(fullPath);
            if (info.Length > maxUntrackedFileBytes)
            {
                throw new InvalidOperationException($"Untracked file '{path}' exceeds the review input size limit.");
            }

            var content = await File.ReadAllBytesAsync(fullPath, cancellationToken);
            files.Add(new UntrackedReviewFile(path, Convert.ToBase64String(content)));
        }

        return new ReviewChangeInput(staged, working, files, committed);
    }

    private static void ensureRegularFile(string root, string fullPath)
    {
        var current = Path.GetFullPath(root);
        var relative = Path.GetRelativePath(current, fullPath);
        foreach (var component in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            current = Path.Combine(current, component);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("Untracked files through symbolic links cannot be reviewed.");
            }
        }
    }

    private async Task<string> runGitAsync(string root, string[] arguments, CancellationToken cancellationToken)
    {
        var result = await commandRunner.RunAsync("git", arguments, root, cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git change collection failed: {result.Output}");
        }

        return result.Output;
    }
}
