using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Runs a fixed set of git operations in the workspace. Changing operations require approval.
/// </summary>
public sealed class GitTool(
    IPathPolicy pathPolicy,
    ICommandRunner commandRunner,
    IApprovalService approvalService,
    string workspaceRoot) : ITool
{
    private static readonly string[] _changingOperations = ["add", "commit"];

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "git",
        "Runs git status, diff, log, add or commit in the workspace. add and commit require user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "operation": { "type": "string", "enum": ["status", "diff", "log", "add", "commit"] },
                "paths": { "type": "array", "items": { "type": "string" } },
                "message": { "type": "string" }
              },
              "required": ["operation"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var operation = ToolJson.GetString(call.Arguments, "operation");
        var arguments = buildArguments(operation, call.Arguments);

        if (_changingOperations.Contains(operation))
        {
            var approved = await approvalService.RequestApprovalAsync(
                Definition.Name,
                $"Run 'git {string.Join(' ', arguments)}'.",
                cancellationToken);

            if (!approved)
            {
                return new(call.Id, ToolStatus.Denied, $"The user denied 'git {operation}'.");
            }
        }

        var result = await commandRunner.RunAsync("git", arguments, workspaceRoot, cancellationToken);

        return ToolJson.FromCommand(call.Id, result);
    }

    private List<string> buildArguments(string operation, JsonElement arguments)
    {
        List<string> result = [operation];

        if (operation == "commit")
        {
            result.AddRange(["-m", ToolJson.GetString(arguments, "message")]);

            return result;
        }

        if (operation == "log")
        {
            result.AddRange(["--oneline", "-n", "20"]);
        }

        var paths = ToolJson.GetStrings(arguments, "paths");

        if (paths.Count > 0)
        {
            result.Add("--");
            result.AddRange(paths.Select(path => Path.GetRelativePath(workspaceRoot, pathPolicy.Resolve(path))));
        }

        return result;
    }
}
