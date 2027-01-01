using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Creates or overwrites a file inside the workspace after the user approves. A file that exists keeps its byte order mark and its line endings.
/// A call with the text that the file contains already needs no approval and writes nothing.
/// </summary>
public sealed class WriteFileTool(IPathPolicy pathPolicy, IApprovalService approvalService) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "write_file",
        "Creates or overwrites a file in the workspace. Requires user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string" },
                "content": { "type": "string" }
              },
              "required": ["path", "content"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var requested = ToolJson.GetString(call.Arguments, "path");
        var content = ToolJson.GetString(call.Arguments, "content");
        var path = pathPolicy.Resolve(requested);

        if (Directory.Exists(path))
        {
            return FileChanges.RefusedDirectory(call, requested, "written");
        }

        var identity = ContentIdentity.Of(path);
        var exists = File.Exists(path);
        var existing = exists ? await FileChanges.ReadAsync(path, cancellationToken) : null;

        // The call names the new text of a file and not its form. So a file that exists keeps its byte order mark and its line endings,
        // although the model writes line feeds.
        var text = existing is null ? content : existing.WithOwnLineEndings(content);
        var note = text == content ? string.Empty : " The file keeps its line endings.";

        if (existing?.Text == text)
        {
            return FileChanges.Unchanged(call, requested, note);
        }

        var change = exists ? FileChanges.Modified(requested, existing?.Text, text) : FileChanges.Added(requested, text);

        var approved = await approvalService.RequestApprovalAsync(
            Definition.Name,
            $"Write {text.Length} characters to '{requested}'.",
            [change],
            cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied writing '{requested}'.");
        }

        // The user approved the change of what the file contained, or a new file, and nothing else.
        if (ContentIdentity.Of(path) != identity)
        {
            return FileChanges.Outdated(call, requested);
        }

        if (existing is not null)
        {
            await existing.WriteAsync(path, text, cancellationToken);
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellationToken);
        }

        return new(call.Id, ToolStatus.Succeeded, $"Wrote {text.Length} characters to '{requested}'.{note}") { Changes = [change] };
    }
}
