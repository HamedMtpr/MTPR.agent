using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Wraps a tool that changes files and invalidates earlier build and test results unless the user denied the call, because a failed command may still have changed files.
/// A call that failed and left the file that it names as it was changed nothing, so the results stay.
/// A change that is found by comparing the workspace and that Git ignores, such as the output of a build, is not recorded: it is no change of the task,
/// and the review of the task cannot read it.
/// </summary>
/// <param name="inner">The tool that can change files.</param>
/// <param name="session">Receives the changes and loses its verification results.</param>
/// <param name="workspaceRoot">The workspace root; changes are found by comparing its content before and after a call.</param>
/// <param name="commandRunner">
/// Reads the Git baseline of the task before the first change, and asks Git which of the changes that were found by comparing the workspace it ignores.
/// </param>
/// <param name="usePathArgument">
/// Whether a <c>path</c> argument of the call names the changed file. Set it to <see langword="false"/> for a tool
/// whose arguments have another meaning, so that its changes are always found by comparing the workspace content.
/// </param>
public sealed class ChangeTrackingTool(
    ITool inner,
    CodingSession session,
    string? workspaceRoot = null,
    ICommandRunner? commandRunner = null,
    bool usePathArgument = true) : ITool
{
    // The paths of one question to Git stay far below the limit of a command line on every system.
    private const int maxIgnoreCheckCharacters = 8_000;

    /// <inheritdoc />
    public ToolDefinition Definition => inner.Definition;

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var path = usePathArgument ? ToolJson.GetOptionalString(call.Arguments, "path", string.Empty) : string.Empty;
        var readOnlyGit = inner.Definition.Name == "git"
            && GitTool.WorkspacePreservingOperations.Contains(ToolJson.GetOptionalString(call.Arguments, "operation", string.Empty));
        var snapshot = !readOnlyGit && path.Length == 0 && workspaceRoot is not null
            ? WorkspaceSnapshot.Capture(workspaceRoot)
            : null;
        var content = contentOf(path);

        // After the call the file can be gone, and nothing says any more how its name was kept.
        var place = placeOf(path);

        if (!readOnlyGit && session.ReviewBaseCommit is null && workspaceRoot is not null && commandRunner is not null)
        {
            await captureReviewBaseAsync(cancellationToken);
        }

        ToolResult result;

        try
        {
            result = await inner.ExecuteAsync(call, cancellationToken);
        }
        catch (Exception exception) when (exception is not PolicyViolationException)
        {
            if (!readOnlyGit && !isUnchanged(path, content))
            {
                await recordChangeAsync(place, snapshot, cancellationToken);
            }

            throw;
        }

        var changedNothing = readOnlyGit
            || result.Status == ToolStatus.Denied
            || (result.Status == ToolStatus.Failed && isUnchanged(path, content));

        if (changedNothing)
        {
            return result;
        }

        var found = await recordChangeAsync(place, snapshot, cancellationToken);

        // A tool that knows its changes describes them better than the comparison of the workspace, which knows only their paths.
        return result.Changes.Count == 0 && found.Count > 0 ? result with { Changes = found } : result;
    }

    /// <returns>
    /// What identifies the content of the file that a call names; <see langword="null"/> when it is not known, because the call names no file,
    /// a directory or a path that the workspace does not allow. The tool itself reports what is wrong with such a path.
    /// </returns>
    private string? contentOf(string path)
    {
        if (path.Length == 0 || workspaceRoot is null)
        {
            return null;
        }

        try
        {
            var file = new WorkspacePathPolicy(workspaceRoot).Resolve(path);

            return Directory.Exists(file) ? null : ContentIdentity.Of(file);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <returns>
    /// The place of the file that a call names, as the file system keeps its names. By this one text the file is found again among the sources of
    /// a target, however the calls write its path. A path that the workspace does not allow stays as it is written.
    /// </returns>
    private string placeOf(string path)
    {
        if (path.Length == 0 || workspaceRoot is null)
        {
            return path;
        }

        try
        {
            return new PathIdentity(workspaceRoot).OfPlace(new WorkspacePathPolicy(workspaceRoot).Resolve(path));
        }
        catch (Exception)
        {
            return path;
        }
    }

    private bool isUnchanged(string path, string? before) => before is not null && before == contentOf(path);

    private async Task captureReviewBaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await commandRunner!.RunAsync("git", ["rev-parse", "--verify", "HEAD"], workspaceRoot!, cancellationToken);
            var commit = result.Output.Trim();
            session.SetReviewBaseCommit(result.ExitCode == 0 && (commit.Length == 40 || commit.Length == 64)
                && commit.All(Uri.IsHexDigit) ? commit : string.Empty);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            session.SetReviewBaseCommit(string.Empty);
        }
    }

    /// <returns>The changes that were found by comparing the workspace.</returns>
    private async Task<IReadOnlyList<FileChange>> recordChangeAsync(string path, WorkspaceSnapshot? before, CancellationToken cancellationToken)
    {
        if (path.Length > 0 || before is null || workspaceRoot is null)
        {
            session.RecordChange(path);
            return [];
        }

        var after = WorkspaceSnapshot.Capture(workspaceRoot);
        if (after is null)
        {
            session.RecordChange();
            return [];
        }

        session.InvalidateVerification();

        var changes = before.FindChanges(after).ToList();
        IReadOnlySet<string> ignored = new HashSet<string>(StringComparer.Ordinal);

        try
        {
            ignored = await ignoredAsync(changes, cancellationToken);
        }
        finally
        {
            // Every change is recorded, also when the question to Git was cancelled: only what Git says it ignores is left out.
            foreach (var changed in changes.Where(change => !ignored.Contains(change)))
            {
                session.RecordChange(changed);
            }
        }

        return [.. changes.Where(change => !ignored.Contains(change)).Select(change => FileChanges.Found(change, before.ChangeTypeOf(change, after)))];
    }

    private async Task<IReadOnlySet<string>> ignoredAsync(List<string> changes, CancellationToken cancellationToken)
    {
        HashSet<string> ignored = new(StringComparer.Ordinal);

        if (commandRunner is null || changes.Count == 0 || cancellationToken.IsCancellationRequested)
        {
            return ignored;
        }

        try
        {
            foreach (var batch in batchesOf(changes))
            {
                // Git lists the paths that it ignores, one in a line and as they were given, and leaves out the files that it tracks,
                // whatever its rules say about them.
                var result = await commandRunner.RunAsync(
                    "git",
                    ["-c", "core.quotePath=false", "check-ignore", "--", .. batch],
                    workspaceRoot!,
                    cancellationToken);

                if (result.ExitCode is not (0 or 1))
                {
                    return new HashSet<string>(StringComparer.Ordinal);
                }

                ignored.UnionWith(result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return ignored;
    }

    private static IEnumerable<List<string>> batchesOf(List<string> paths)
    {
        List<string> batch = [];
        var characters = 0;

        foreach (var path in paths)
        {
            if (batch.Count > 0 && characters + path.Length > maxIgnoreCheckCharacters)
            {
                yield return batch;
                batch = [];
                characters = 0;
            }

            batch.Add(path);
            characters += path.Length + 1;
        }

        yield return batch;
    }
}
