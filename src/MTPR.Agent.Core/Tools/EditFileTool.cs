using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Replaces exact parts of a text file inside the workspace after the user approves.
/// Either every edit of a call is applied or the file stays as it is. Edits that leave the text as it is need no approval and write nothing.
/// </summary>
public sealed class EditFileTool(IPathPolicy pathPolicy, IApprovalService approvalService) : ITool
{
    private const string unixLineEnding = "\n";
    private const string windowsLineEnding = "\r\n";

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "edit_file",
        "Replaces parts of a text file in the workspace. Every edit replaces 'old_text' with 'new_text'. 'old_text' must occur exactly once"
        + " in the file unless 'replace_all' is true; include neighbouring lines to make it unique. The edits are applied in their order,"
        + " and either all of them are applied or none. Use it instead of write_file to change a part of a file. Requires user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string" },
                "edits": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "old_text": { "type": "string" },
                      "new_text": { "type": "string" },
                      "replace_all": { "type": "boolean" }
                    },
                    "required": ["old_text", "new_text"],
                    "additionalProperties": false
                  }
                }
              },
              "required": ["path", "edits"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var requested = ToolJson.GetString(call.Arguments, "path");
        var path = pathPolicy.Resolve(requested);
        var edits = call.Arguments.GetProperty("edits").EnumerateArray().ToList();

        if (Directory.Exists(path))
        {
            return FileChanges.RefusedDirectory(call, requested, "edited");
        }

        if (!File.Exists(path))
        {
            return failed(call, $"The file '{requested}' does not exist. Use write_file to create a file.");
        }

        if (edits.Count == 0)
        {
            return failed(call, "At least one edit is required.");
        }

        var file = await Utf8TextFile.ReadAsync(path, cancellationToken);

        if (file is null)
        {
            return failed(call, $"The file '{requested}' is not UTF-8 text and cannot be edited.");
        }

        var content = file.Text;

        // The model writes line feeds. A file with Windows line endings is matched and changed with its own line endings.
        var lineEnding = content.Contains(windowsLineEnding, StringComparison.Ordinal) ? windowsLineEnding : unixLineEnding;

        for (var index = 0; index < edits.Count; index++)
        {
            var (edited, problem) = apply(content, edits[index], lineEnding);

            if (edited is null)
            {
                return failed(call, $"Edit {index + 1} of '{requested}' was not applied: {problem} No edit was applied.");
            }

            content = edited;
        }

        // An edit can replace a text with itself, and a later edit can take an earlier one back.
        if (content == file.Text)
        {
            return FileChanges.Unchanged(call, requested);
        }

        var change = FileChanges.Modified(requested, file.Text, content);
        var approved = await approvalService.RequestApprovalAsync(
            Definition.Name,
            $"Apply {edits.Count} edit(s) to '{requested}'.",
            [change],
            cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied editing '{requested}'.");
        }

        // The whole file is written, so what somebody changed in it in the meantime would be lost.
        if (ContentIdentity.Of(path) != file.Identity)
        {
            return FileChanges.Outdated(call, requested);
        }

        await file.WriteAsync(path, content, cancellationToken);

        return new(call.Id, ToolStatus.Succeeded, $"Applied {edits.Count} edit(s) to '{requested}'.") { Changes = [change] };
    }

    /// <returns>The edited content, or the reason why the edit cannot be applied.</returns>
    private static (string? Content, string Problem) apply(string content, JsonElement edit, string lineEnding)
    {
        var oldText = withLineEnding(ToolJson.GetString(edit, "old_text"), lineEnding);
        var newText = withLineEnding(ToolJson.GetString(edit, "new_text"), lineEnding);

        if (oldText.Length == 0)
        {
            return (null, "'old_text' must not be empty.");
        }

        var occurrences = content.Split(oldText).Length - 1;

        if (occurrences == 0)
        {
            return (null, "'old_text' was not found. Read the file and copy the text exactly.");
        }

        return occurrences > 1 && !ToolJson.GetFlag(edit, "replace_all")
            ? (null, $"'old_text' occurs {occurrences} times. Add neighbouring lines to make it unique, or set 'replace_all'.")
            : (content.Replace(oldText, newText, StringComparison.Ordinal), string.Empty);
    }

    private static string withLineEnding(string text, string lineEnding) =>
        text
            .Replace(windowsLineEnding, unixLineEnding, StringComparison.Ordinal)
            .Replace(unixLineEnding, lineEnding, StringComparison.Ordinal);

    private static ToolResult failed(ToolCall call, string message) => new(call.Id, ToolStatus.Failed, message);
}
