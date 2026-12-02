using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Wraps a tool that changes files and invalidates earlier build and test results unless the user denied the call, because a failed command may still have changed files.
/// </summary>
public sealed class ChangeTrackingTool(ITool inner, CodingSession session, string? workspaceRoot = null) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition => inner.Definition;

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var path = ToolJson.GetOptionalString(call.Arguments, "path", string.Empty);
        var readOnlyGit = inner.Definition.Name == "git"
            && new[] { "status", "diff", "log" }.Contains(ToolJson.GetOptionalString(call.Arguments, "operation", string.Empty));
        var snapshot = !readOnlyGit && path.Length == 0 && workspaceRoot is not null
            ? WorkspaceSnapshot.Capture(workspaceRoot)
            : null;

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
