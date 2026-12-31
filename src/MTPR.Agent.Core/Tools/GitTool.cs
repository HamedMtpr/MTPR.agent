using System.Text.Json;
using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Runs a fixed set of git operations in the workspace. Changing operations require approval.
/// </summary>
public sealed partial class GitTool(
    IPathPolicy pathPolicy,
    ICommandRunner commandRunner,
    IApprovalService approvalService,
    string workspaceRoot) : ITool
{
    private const string createBranch = "create_branch";

    private static readonly string[] changingOperations = ["add", "commit", createBranch];

    /// <summary>
    /// Gets the operations that only read the repository and never change files or the index.
    /// </summary>
    public static IReadOnlyList<string> ReadOnlyOperations { get; } = ["status", "diff", "log", "show", "blame", "branch", "summary"];

    /// <summary>
    /// Gets the operations that change neither the files of the workspace nor what a review of the task reads.
    /// Besides the read-only operations this is the creation of a branch, which keeps the commit and the working tree.
    /// </summary>
    public static IReadOnlyList<string> WorkspacePreservingOperations { get; } = [.. ReadOnlyOperations, createBranch];

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "git",
        "Runs git status, diff, log, show, blame, branch, summary, add, commit or create_branch in the workspace."
        + " diff and log accept a 'revision' or a range such as 'main..HEAD'. show needs a 'revision' and shows what the commit changed,"
        + " as a summary or in full for the given paths. blame needs one path and names the commit of every line, for 'lines' such as '10,40' when given."
        + " create_branch creates the 'branch' and switches to it. add, commit and create_branch require user approval."
        + " commit accepts an optional all flag to stage all tracked changes before committing. Commit messages must follow " + CommitMessageValidator.ExpectedFormat + ".",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "operation": {
                  "type": "string",
                  "enum": ["status", "diff", "log", "show", "blame", "branch", "summary", "add", "commit", "create_branch"]
                },
                "paths": { "type": "array", "items": { "type": "string" } },
                "message": { "type": "string" },
                "all": { "type": "boolean" },
                "revision": { "type": "string" },
                "lines": { "type": "string" },
                "branch": { "type": "string" }
              },
              "required": ["operation"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var operation = ToolJson.GetString(call.Arguments, "operation");
        var problem = findProblem(operation, call.Arguments);

        if (problem is not null)
        {
            return new(call.Id, ToolStatus.Failed, problem);
        }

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

    /// <returns>What is wrong with the arguments of the operation, or <see langword="null"/> when they can be passed to git.</returns>
    private static string? findProblem(string operation, JsonElement arguments)
    {
        var revision = ToolJson.GetOptionalString(arguments, "revision", string.Empty);

        // A value that starts with a hyphen would be read by git as an option.
        if (revision.Length > 0 && !revisionPattern().IsMatch(revision))
        {
            return "A revision is a commit, a branch, a tag or a range of them, such as 'HEAD~2' or 'main..HEAD'.";
        }

        return operation switch
        {
            "show" when revision.Length == 0 => "The 'show' operation needs a 'revision'.",
            "blame" when ToolJson.GetStrings(arguments, "paths").Count != 1 => "The 'blame' operation needs exactly one path.",
            "blame" when !linesPattern().IsMatch(ToolJson.GetOptionalString(arguments, "lines", "1,1")) =>
                "The 'lines' of a blame are the first and the last line, such as '10,40'.",
            createBranch when !isBranchName(ToolJson.GetOptionalString(arguments, "branch", string.Empty)) =>
                "The 'create_branch' operation needs a 'branch' of letters, digits, '.', '_', '-' and '/' that starts with a letter or a digit and has no '..'.",
            _ => null
        };
    }

    private static bool isBranchName(string name) => branchPattern().IsMatch(name) && !name.Contains("..", StringComparison.Ordinal);

    private List<string> buildArguments(string operation, JsonElement arguments)
    {
        if (operation == "commit")
        {
            List<string> commit = ["commit"];

            if (ToolJson.GetFlag(arguments, "all"))
            {
                commit.Add("-a");
            }

            commit.AddRange(["-m", ToolJson.GetString(arguments, "message")]);

            return commit;
        }

        var revision = ToolJson.GetOptionalString(arguments, "revision", string.Empty);
        var paths = ToolJson.GetStrings(arguments, "paths");
        List<string> result = operation switch
        {
            "branch" => ["branch", "--show-current"],
            "summary" => ["status", "--short"],
            createBranch => ["switch", "-c", ToolJson.GetString(arguments, "branch")],
            "log" => ["log", "--oneline", "-n", "20"],

            // Without paths a commit is summarized, because its whole content can be very long.
            "show" => paths.Count == 0 ? ["show", "--no-color", "--stat"] : ["show", "--no-color"],
            "blame" => arguments.TryGetProperty("lines", out var lines) ? ["blame", "-L", lines.GetString()!] : ["blame"],
            _ => [operation]
        };

        if (revision.Length > 0 && operation is "diff" or "log" or "show" or "blame")
        {
            result.Add(revision);
        }

        if (paths.Count > 0 && operation is not ("branch" or "summary" or createBranch))
        {
            result.Add("--");
            result.AddRange(paths.Select(path => nameForGit(operation, path)));
        }

        return result;
    }

    /// <summary>
    /// Gets the pattern by which Git finds the file that the file system finds. Git compares names letter by letter, also where the file system
    /// finds one file in every case of its letters. It would find nothing then, and say nothing about it, so it is told to ignore the case.
    /// </summary>
    /// <param name="written">The path as the call writes it, relative to the workspace.</param>
    /// <param name="kept">The same path with every name in the way in which the file system keeps it.</param>
    internal static string PatternFor(string written, string kept) => written == kept ? written : $":(icase){written}";

    // A blame takes a path and no pattern, and it says which path it does not know.
    private string nameForGit(string operation, string path)
    {
        var place = pathPolicy.Resolve(path);
        var written = RepositoryPath.ToRelative(workspaceRoot, place);

        return operation == "blame" ? written : PatternFor(written, new PathIdentity(workspaceRoot).OfPlace(place));
    }

    private async Task<CommandResult> buildApprovalMessageAsync(string operation, JsonElement arguments, CancellationToken cancellationToken)
    {
        if (operation == createBranch)
        {
            return new(0, $"Create the branch '{ToolJson.GetString(arguments, "branch")}' and switch to it.");
        }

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

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_./~^@{}:-]{0,199}\z")]
    private static partial Regex revisionPattern();

    [GeneratedRegex(@"^[1-9][0-9]{0,8},[1-9][0-9]{0,8}\z")]
    private static partial Regex linesPattern();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._/-]{0,99}\z")]
    private static partial Regex branchPattern();
}
