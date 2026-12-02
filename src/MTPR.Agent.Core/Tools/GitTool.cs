using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Validators;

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
    private static readonly string[] changingOperations = ["add", "commit"];

    /// <summary>
    /// Gets the operations that only read the repository and never change files or the index.
    /// </summary>
    public static IReadOnlyList<string> ReadOnlyOperations { get; } = ["status", "diff", "log", "branch", "summary"];

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "git",
        "Runs git status, diff, log, branch, summary, add or commit in the workspace. add and commit require user approval. commit accepts an optional all flag to stage all tracked changes before committing. Commit messages must follow " + CommitMessageValidator.ExpectedFormat + ".",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "operation": { "type": "string", "enum": ["status", "diff", "log", "branch", "summary", "add", "commit"] },
                "paths": { "type": "array", "items": { "type": "string" } },
                "message": { "type": "string" },
                "all": { "type": "boolean" }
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

        if (operation == "commit" && !CommitMessageValidator.IsValid(ToolJson.GetString(call.Arguments, "message")))
        {
            return new(call.Id, ToolStatus.Failed, $"The commit message must follow {CommitMessageValidator.ExpectedFormat}.");
        }

        if (changingOperations.Contains(operation))
        {
            var message = operation == "commit" && ToolJson.GetFlag(call.Arguments, "all")
                ? "Stage all tracked changes and commit."
                : $"Run 'git {string.Join(' ', arguments)}'.";

            var approved = await approvalService.RequestApprovalAsync(
                Definition.Name,
                message,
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
            if (ToolJson.GetFlag(arguments, "all"))
            {
                result.Add("-a");
            }

            result.AddRange(["-m", ToolJson.GetString(arguments, "message")]);

            return result;
        }

        if (operation == "branch")
        {
            return ["branch", "--show-current"];
        }

        if (operation == "summary")
        {
            return ["diff", "--stat"];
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
