using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Prepares the title and the description of a pull request for the verified changes of the task and keeps them with the task.
/// Nothing is pushed and no pull request is opened: the host decides what happens with the description.
/// </summary>
/// <param name="session">Holds the evidence of the task and receives the pull request.</param>
/// <param name="commandRunner">Runs Git to read the branch, the commits and the changed files.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
public sealed class PreparePullRequestTool(CodingSession session, ICommandRunner commandRunner, string workspaceRoot) : ITool
{
    private const int maxTitleCharacters = 120;
    private const int maxSummaryCharacters = 6_000;
    private const int maxCommits = 50;

    // Paths are written as they are and not as escaped text, and no warning about line endings is mixed into the output.
    private static readonly string[] settings = ["-c", "core.quotePath=false", "-c", "core.safecrlf=false"];

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "prepare_pull_request",
        "Prepares the title and the description of a pull request for the changes of the task. Give the 'title' and a 'summary' of what changed"
        + " and why. The tool adds the task, the branch, the commits, the changed files, the plan, the progress notes and the results of the build,"
        + " the tests and the review. Call it after the last test run and the review. Nothing is pushed; a later change or test run discards the description.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "title": { "type": "string" },
                "summary": { "type": "string" }
              },
              "required": ["title", "summary"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var title = ContextText.SingleLine(ToolJson.GetString(call.Arguments, "title"));
        var summary = ToolJson.GetString(call.Arguments, "summary").Trim();

        if (title.Length is 0 or > maxTitleCharacters)
        {
            return failed(call, $"The title needs one line of at most {maxTitleCharacters} characters.");
        }

        if (summary.Length is 0 or > maxSummaryCharacters)
        {
            return failed(call, $"The summary needs text of at most {maxSummaryCharacters} characters.");
        }

        if (session.ChangedPaths.Count == 0)
        {
            return failed(call, "The task has not changed anything, so there is nothing to describe in a pull request.");
        }

        if (session.Build != VerificationState.Passed || session.Tests != VerificationState.Passed)
        {
            return failed(call, "Build the code and run every test first. A pull request is prepared for changes that are verified.");
        }

        if (string.IsNullOrEmpty(session.ReviewBaseCommit))
        {
            return failed(
                call,
                "The commit from before the first change is not known, so Git cannot tell what the task changed."
                + " The workspace must be a Git repository with at least one commit.");
        }

        var facts = await collectAsync(session.ReviewBaseCommit, cancellationToken);

        if (facts is null)
        {
            return failed(call, "Git could not describe the changes of the task. Look at the repository with git status.");
        }

        var draft = PullRequestComposer.Compose(title, summary, session, facts);

        session.SetPullRequest(draft);

        return new(
            call.Id,
            ToolStatus.Succeeded,
            "The pull request is prepared and kept with the task. A later change or test run discards it."
            + $"{Environment.NewLine}{Environment.NewLine}# {draft.Title}{Environment.NewLine}{Environment.NewLine}{draft.Body}");
    }

    /// <returns>What Git knows about the changes since the commit, or <see langword="null"/> when a Git command failed.</returns>
    private async Task<PullRequestFacts?> collectAsync(string baseCommit, CancellationToken cancellationToken)
    {
        string[][] commands =
        [
            ["rev-parse", "--abbrev-ref", "HEAD"],
            ["log", "--no-decorate", "--oneline", "-n", $"{maxCommits}", $"{baseCommit}..HEAD"],
            ["diff", "--name-status", baseCommit],
            ["ls-files", "--others", "--exclude-standard"],
            ["diff", "--shortstat", baseCommit],
            ["status", "--porcelain"]
        ];
        List<string> outputs = [];

        foreach (var arguments in commands)
        {
            var result = await commandRunner.RunAsync("git", [.. settings, .. arguments], workspaceRoot, cancellationToken);

            if (result.ExitCode != 0)
            {
                return null;
            }

            outputs.Add(result.Output);
        }

        var files = lines(outputs[2])
            .Select(line => line.Split('\t'))
            .Where(fields => fields.Length > 1 && fields[0].Length > 0)
            .Select(fields => (Path: fields[^1], Change: describeChange(fields[0])))
            .Concat(lines(outputs[3]).Select(path => (Path: path, Change: "added")))
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToList();

        return new(outputs[0].Trim(), lines(outputs[1]), files, outputs[4].Trim(), lines(outputs[5]).Count);
    }

    // Git marks a change with a letter; a renamed or a copied file also has the similarity of its content, as in 'R087'.
    private static string describeChange(string status) =>
        status[..1] switch
        {
            "A" => "added",
            "D" => "deleted",
            "R" => "renamed",
            "C" => "copied",
            _ => "modified"
        };

    private static List<string> lines(string output) =>
        [.. output.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0)];

    private static ToolResult failed(ToolCall call, string message) => new(call.Id, ToolStatus.Failed, message);
}
