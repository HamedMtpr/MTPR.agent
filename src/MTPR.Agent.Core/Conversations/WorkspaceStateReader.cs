using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Conversations;

/// <summary>
/// Reads which files of a workspace are not as they are in a commit, and what identifies their content. Git names the files, so that only
/// changed ones are read. A workspace whose state cannot be read, because it is no repository, Git fails or too much changed, has no known state:
/// a conversation goes on without it.
/// </summary>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="commandRunner">Runs Git.</param>
/// <param name="timeLimit">How long a call may take, because the user waits for it; <see langword="null"/> for thirty seconds.</param>
internal sealed class WorkspaceStateReader(string workspaceRoot, ICommandRunner commandRunner, TimeSpan? timeLimit = null)
{
    private const int maxFiles = 2_000;

    private static readonly TimeSpan defaultTimeLimit = TimeSpan.FromSeconds(30);

    /// <param name="commit">The commit to compare with; <see langword="null"/> for the current one.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The state, or <see langword="null"/> when it is not known. The call does not throw, also not when it is cancelled.</returns>
    public async Task<WorkspaceState?> ReadAsync(string? commit, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeLimit ?? defaultTimeLimit);

        try
        {
            commit ??= await currentCommitAsync(limit.Token);

            var differing = await listAsync(
                ["-c", "core.safecrlf=false", "diff", "--name-only", "-z", "--relative", "--no-renames", "--ignore-submodules", commit, "--"],
                limit.Token);
            var untracked = await listAsync(["ls-files", "--others", "--exclude-standard", "-z"], limit.Token);
            var paths = differing.Union(untracked, StringComparer.Ordinal).ToList();

            if (paths.Count > maxFiles)
            {
                return null;
            }

            Dictionary<string, string> files = new(StringComparer.Ordinal);

            foreach (var path in paths)
            {
                limit.Token.ThrowIfCancellationRequested();
                files[path] = ContentIdentity.Of(Path.Combine(workspaceRoot, path));
            }

            return new(commit, files);
        }
        catch (Exception)
        {
            // The state only serves to tell the model what changed between two messages. Nothing that goes wrong here may end the run of a message.
            return null;
        }
    }

    /// <returns>
    /// The paths of changed files in the form in which Git names them, every file once, however the model wrote it. An unknown path stays empty.
    /// </returns>
    public IReadOnlyList<string> PathsOf(IEnumerable<string> changed)
    {
        var places = new PathIdentity(workspaceRoot);

        return [.. changed.Select(places.Of).Distinct(StringComparer.Ordinal)];
    }

    private async Task<string> currentCommitAsync(CancellationToken cancellationToken)
    {
        var commit = (await runGitAsync(["rev-parse", "--verify", "HEAD"], cancellationToken)).Trim();

        return commit.Length is 40 or 64 && commit.All(char.IsAsciiHexDigit)
            ? commit
            : throw new InvalidOperationException("Git did not name the current commit.");
    }

    // Every path ends with a null character. What follows the last one is a warning that Git wrote, and a line break inside a path
    // is most often a warning in front of it. A list that cannot be read for certain is no list.
    private async Task<IEnumerable<string>> listAsync(string[] arguments, CancellationToken cancellationToken)
    {
        var output = await runGitAsync(arguments, cancellationToken);
        var paths = output[..(output.LastIndexOf('\0') + 1)].Split('\0', StringSplitOptions.RemoveEmptyEntries);

        // Git names a repository inside the workspace that is no part of it as a directory, which has no content to compare.
        return paths.Any(path => path.Contains('\n', StringComparison.Ordinal))
            ? throw new InvalidOperationException("Git returned an invalid list of files.")
            : paths.Where(path => !path.EndsWith('/'));
    }

    private async Task<string> runGitAsync(string[] arguments, CancellationToken cancellationToken)
    {
        var result = await commandRunner.RunAsync("git", arguments, workspaceRoot, cancellationToken);

        return result.ExitCode == 0 ? result.Output : throw new InvalidOperationException("Git could not be asked for the state of the workspace.");
    }
}
