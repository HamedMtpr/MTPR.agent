using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Lists the files and directories directly inside a workspace directory.
/// </summary>
public sealed class ListDirectoryTool(IPathPolicy pathPolicy) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "list_directory",
        "Lists files and directories in a workspace directory. Directories end with '/'.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var named = ToolJson.GetOptionalString(call.Arguments, "path", ".");
        var path = pathPolicy.Resolve(named);

        // The model reads what is wrong and what to do instead, with the path as it wrote it.
        if (File.Exists(path))
        {
            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Failed, $"'{named}' is a file. Use read_file to read it."));
        }

        if (!Directory.Exists(path))
        {
            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Failed, $"The directory '{named}' does not exist."));
        }

        var entries = Directory.
            EnumerateFileSystemEntries(path).
            Select(entry => Directory.Exists(entry) ? Path.GetFileName(entry) + "/" : Path.GetFileName(entry)).
            Order(StringComparer.Ordinal).
            ToList();

        var content = entries.Count == 0 ? "(empty)" : string.Join('\n', entries);

        return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, content));
    }
}
