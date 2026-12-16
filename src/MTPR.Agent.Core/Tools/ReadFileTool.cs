using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Reads the text content of a file inside the workspace.
/// </summary>
public sealed class ReadFileTool(IPathPolicy pathPolicy) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "read_file",
        "Reads the text content of a file in the workspace.",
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
        var named = ToolJson.GetString(call.Arguments, "path");
        var path = pathPolicy.Resolve(named);

        // What the system says about a directory depends on the system: on Windows it is that the access is denied, with the full path.
        // The model reads what is wrong and what to do instead, with the path as it wrote it.
        if (Directory.Exists(path))
        {
            return new(call.Id, ToolStatus.Failed, $"'{named}' is a directory. Use list_directory to see what it holds.");
        }

        if (!File.Exists(path))
        {
            return new(call.Id, ToolStatus.Failed, $"The file '{named}' does not exist.");
        }

        var content = await File.ReadAllTextAsync(path, cancellationToken);

        return new(call.Id, ToolStatus.Succeeded, content);
    }
}
