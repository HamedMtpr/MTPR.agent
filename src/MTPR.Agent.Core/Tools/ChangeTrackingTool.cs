using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Wraps a tool that changes files, records what its calls changed and invalidates earlier build and test results.
/// The content of the files says what changed, and never the result of a call: a call that succeeds can write what a file contains already,
/// and a call that fails can have written a part of its change. A call that left the file that it names as it was changed nothing, so the results stay,
/// like those before a call that the user denied. A command invalidates them also when it changed no file, because it can change more than files.
/// A tool that can change nothing else, such as the one that moves a file, keeps them then.
/// What a call changes that names no file, or a directory, is found by comparing the workspace before and after it. What Git ignores of that, such as
/// the output of a build, is not recorded: it is no change of the task, and the review of the task cannot read it.
/// </summary>
/// <param name="inner">The tool that can change files.</param>
/// <param name="session">Receives the changes and loses its verification results.</param>
/// <param name="workspaceRoot">The workspace root; changes are found by comparing its content before and after a call.</param>
/// <param name="commandRunner">
/// Reads the Git baseline of the task before the first change, and asks Git which of the changes that were found by comparing the workspace it ignores.
/// </param>
/// <param name="usePathArgument">
/// Whether a <c>path</c> argument of the call names the only file that the call can change. Set it to <see langword="false"/> for a tool
/// that can change other files too, or whose argument has another meaning, so that its changes are always found by comparing the workspace content.
/// </param>
/// <param name="changesOnlyFiles">
/// Whether the tool can change nothing but the files of the workspace. Its call then keeps the results when every file is as it was before,
/// also when the call names no file.
/// </param>
public sealed class ChangeTrackingTool(
    ITool inner,
    CodingSession session,
    string? workspaceRoot = null,
    ICommandRunner? commandRunner = null,
    bool usePathArgument = true,
    bool changesOnlyFiles = false) : ITool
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
        var snapshot = !readOnlyGit && workspaceRoot is not null && (path.Length == 0 || ask(path, Directory.Exists))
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
            if (!readOnlyGit)
            {
                await recordChangesAsync(place, content, contentOf(path), snapshot, cancellationToken);
            }

            throw;
        }

        if (readOnlyGit || result.Status == ToolStatus.Denied)
        {
            return result;
        }

        var (changed, found) = await recordChangesAsync(place, content, contentOf(path), snapshot, cancellationToken);

        if (!changed)
        {
            return result with { Changes = [] };
        }

        // A tool that knows its changes describes them better than the comparison of the workspace, which knows only their paths.
        return result.Changes.Count == 0 && found.Count > 0 ? result with { Changes = found } : result;
    }

    /// <returns>
    /// What identifies the content of the file that a call names; <see langword="null"/> when it is not known, because the call names no file,
    /// a directory or a path that the workspace does not allow.
    /// </returns>
    private string? contentOf(string path) => ask(path, file => Directory.Exists(file) ? null : ContentIdentity.OfWhole(file));

    /// <returns>
    /// The place that a call names, as the file system keeps its names. By this one text a file is found again among the sources of
    /// a target, however the calls write its path. A path that the workspace does not allow stays as it is written.
    /// </returns>
    private string placeOf(string path) => ask(path, place => new PathIdentity(workspaceRoot).OfPlace(place)) ?? path;

    /// <param name="path">The path as the call writes it.</param>
    /// <param name="question">Answers a question about the place with a full path.</param>
    /// <returns>
    /// The answer about the place that a call names; the default when the call names none, and when the place cannot be read or the workspace does not
    /// allow it. The tool itself reports what is wrong with such a path.
    /// </returns>
    private T? ask<T>(string path, Func<string, T> question)
    {
        if (path.Length == 0 || workspaceRoot is null)
        {
            return default;
        }

        try
        {
            return question(new WorkspacePathPolicy(workspaceRoot).Resolve(path));
        }
        catch (Exception)
        {
            return default;
        }
    }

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

    /// <param name="place">The place that the call names; empty when it names none.</param>
    /// <param name="before">What identifies the content of the file at that place before the call; <see langword="null"/> when it is not known.</param>
    /// <param name="after">What identifies the content of that file after the call; <see langword="null"/> when it is not known.</param>
    /// <param name="snapshot">
    /// The workspace before a call that names no file; <see langword="null"/> when the call names one, or when there is nothing to compare with.
    /// </param>
    /// <param name="cancellationToken">Cancels the question which of the changes Git ignores.</param>
    /// <returns>Whether the call changed something, as far as it is known, and the changes that were found by comparing the workspace.</returns>
    private async Task<(bool Changed, IReadOnlyList<FileChange> Found)> recordChangesAsync(
        string place,
        string? before,
        string? after,
        WorkspaceSnapshot? snapshot,
        CancellationToken cancellationToken)
    {
        // Two contents that are not known are not one content.
        if (before is not null && before == after)
        {
            return (Changed: false, Found: []);
        }

        if (snapshot is null)
        {
            session.RecordChange(place, before, after);
            return (Changed: true, Found: []);
        }

        if (WorkspaceSnapshot.Capture(workspaceRoot!) is not { } present)
        {
            session.RecordChange();
            return (Changed: true, Found: []);
        }

        var changes = snapshot.FindChanges(present).ToList();

        // A command can change more than files, and a call that names a directory nothing but what is in it.
        if (changes.Count > 0 || (place.Length == 0 && !changesOnlyFiles))
        {
            session.InvalidateVerification();
        }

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
                session.RecordChange(changed, snapshot.IdentityOf(changed), present.IdentityOf(changed));
            }
        }

        var found = changes
            .Where(change => !ignored.Contains(change))
            .Select(change => FileChanges.Found(change, snapshot.ChangeTypeOf(change, present)))
            .ToList();

        return (changes.Count > 0, found);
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
