using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Wraps a tool that changes files and invalidates earlier build and test results unless the user denied the call, because a failed command may still have changed files.
/// </summary>
/// <param name="inner">The tool that can change files.</param>
/// <param name="session">Receives the changes and loses its verification results.</param>
/// <param name="workspaceRoot">The workspace root; changes are found by comparing its content before and after a call.</param>
/// <param name="commandRunner">Reads the Git baseline of the task before the first change.</param>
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

        if (!readOnlyGit && session.ReviewBaseCommit is null && workspaceRoot is not null && commandRunner is not null)
        {
            await captureReviewBaseAsync(cancellationToken);
        }

        try
        {
            var result = await inner.ExecuteAsync(call, cancellationToken);

            if (result.Status != ToolStatus.Denied && !readOnlyGit)
            {
                recordChange(path, snapshot);
            }

            return result;
        }
        catch (Exception exception) when (exception is not PolicyViolationException)
        {
            if (!readOnlyGit)
            {
                recordChange(path, snapshot);
            }

            throw;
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

    private void recordChange(string path, WorkspaceSnapshot? before)
    {
        if (path.Length > 0 || before is null || workspaceRoot is null)
        {
            session.RecordChange(path);
            return;
        }

        var after = WorkspaceSnapshot.Capture(workspaceRoot);
        if (after is null)
        {
            session.RecordChange();
            return;
        }

        session.InvalidateVerification();
        foreach (var changed in before.FindChanges(after))
        {
            session.RecordChange(changed);
        }
    }
}
