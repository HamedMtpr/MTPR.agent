using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Moves or renames a file inside the workspace after the user approves. An existing file is never overwritten.
/// </summary>
public sealed class MoveFileTool(IPathPolicy pathPolicy, IApprovalService approvalService) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "move_file",
        "Moves or renames a file in the workspace. The destination must not exist, and missing directories are created."
        + " What refers to the file, such as a namespace or a project item, is not changed. Requires user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "source": { "type": "string" },
                "destination": { "type": "string" }
              },
              "required": ["source", "destination"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var requestedSource = ToolJson.GetString(call.Arguments, "source");
        var requestedDestination = ToolJson.GetString(call.Arguments, "destination");
        var source = pathPolicy.Resolve(requestedSource);
        var destination = pathPolicy.Resolve(requestedDestination);

        if (Directory.Exists(source))
        {
            return FileChanges.RefusedDirectory(call, requestedSource, "moved");
        }

        if (!File.Exists(source))
        {
            return new(call.Id, ToolStatus.Failed, $"The file '{requestedSource}' does not exist.");
        }

        if (File.Exists(destination) || Directory.Exists(destination))
        {
            return new(call.Id, ToolStatus.Failed, $"'{requestedDestination}' already exists. Nothing is overwritten.");
        }

        var change = FileChanges.Moved(requestedSource, requestedDestination);
        var approved = await approvalService.RequestApprovalAsync(
            Definition.Name,
            $"Move '{requestedSource}' to '{requestedDestination}'.",
            [change],
            cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied moving '{requestedSource}'.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Move(source, destination);

        return new(call.Id, ToolStatus.Succeeded, $"Moved '{requestedSource}' to '{requestedDestination}'.") { Changes = [change] };
    }
}
