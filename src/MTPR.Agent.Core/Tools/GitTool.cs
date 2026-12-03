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
            var preview = await buildApprovalMessageAsync(operation, call.Arguments, cancellationToken);
            if (preview.ExitCode != 0)
            {
                return new(call.Id, ToolStatus.Failed, $"Cannot preview git changes: {preview.Output}");
            }

            var approved = await approvalService.RequestApprovalAsync(
                Definition.Name,
                preview.Output,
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
            return ["status", "--short"];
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

    private async Task<CommandResult> buildApprovalMessageAsync(string operation, JsonElement arguments, CancellationToken cancellationToken)
    {
        if (operation == "add")
        {
            var paths = ToolJson.GetStrings(arguments, "paths");
            var stagingMessage = paths.Count > 0
                ? $"Stage {paths.Count} file(s): {string.Join(", ", paths)}"
                : "Run git add without paths";
            return new(0, stagingMessage);
        }

        var message = ToolJson.GetString(arguments, "message");
        var useAll = ToolJson.GetFlag(arguments, "all");

        var statusResult = await commandRunner
            .RunAsync("git", ["status", "--porcelain=v1", "--untracked-files=no"], workspaceRoot, cancellationToken);

        if (statusResult.ExitCode != 0)
        {
            return statusResult;
        }

        var changes = statusResult.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 2 && (line[0] != ' ' || (useAll && line[1] != ' ')))
            .ToList();

        var scope = useAll
            ? $"{changes.Count} file(s) (staged + unstaged tracked)"
            : $"{changes.Count} file(s) (staged only)";

        return new(0, $"Commit {scope} with message: {message}{Environment.NewLine}{string.Join(Environment.NewLine, changes)}");
    }
}
