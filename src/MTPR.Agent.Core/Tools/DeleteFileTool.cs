using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Deletes a file inside the workspace after the user approves.
/// </summary>
public sealed class DeleteFileTool(IPathPolicy pathPolicy, IApprovalService approvalService) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "delete_file",
        "Deletes a file in the workspace. Directories cannot be deleted. Requires user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string" }
              },
              "required": ["path"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var requested = ToolJson.GetString(call.Arguments, "path");
        var path = pathPolicy.Resolve(requested);

        if (!File.Exists(path))
        {
            return new(
                call.Id,
                ToolStatus.Failed,
                Directory.Exists(path)
                    ? $"'{requested}' is a directory. Only files can be deleted."
                    : $"The file '{requested}' does not exist.");
        }

        var identity = ContentIdentity.Of(path);
        var change = FileChanges.Deleted(requested, (await FileChanges.ReadAsync(path, cancellationToken))?.Text);
        var approved = await approvalService.RequestApprovalAsync(Definition.Name, $"Delete '{requested}'.", [change], cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied deleting '{requested}'.");
        }

        // The user agreed to lose what the file contained, and not what somebody wrote into it in the meantime.
        if (ContentIdentity.Of(path) != identity)
        {
            return FileChanges.Outdated(call, requested);
        }

        File.Delete(path);

        return new(call.Id, ToolStatus.Succeeded, $"Deleted '{requested}'.") { Changes = [change] };
    }
}
