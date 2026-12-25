using System.Globalization;
using System.Text.RegularExpressions;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Following;

/// <summary>
/// Shows the events of a run as lines of text. The steps that every model call and every tool call takes say nothing that the lines
/// after them do not say, so they are left out.
/// </summary>
/// <param name="output">Receives the lines.</param>
internal sealed partial class EventPrinter(TextWriter output)
{
    private const int longestMessage = 300;
    private const int mostChangedFiles = 50;

    // What belongs to a line stands below it and further in. A line that a run wrote can therefore not be taken for one of the client.
    private const string margin = "     ";

    private static readonly string[] quiet = ["modelRequested", "modelResponded", "toolStarted"];

    /// <summary>
    /// Shows the session that a run works in.
    /// </summary>
    public void Session(SessionInfo session, bool opened) =>
        output.WriteLine(opened ? $"Session {session.Id} opened on '{session.Workspace}'." : $"Session {session.Id} on '{session.Workspace}'.");

    /// <summary>
    /// Shows an event. An event of a type that a later version of the protocol added is left out.
    /// </summary>
    public void Print(ServiceEvent happened)
    {
        switch (happened.Type)
        {
            case ServiceEventTypes.RunStarted:
                output.WriteLine($"Run {happened.Run} started by {happened.Client}: {describe(happened.Task!)}");
                break;
            case ServiceEventTypes.Agent when !quiet.Contains(happened.Kind!):
                output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{happened.Iteration,4} {happened.Kind}: {shorten(happened.Message!)}"));
                changed(happened.Call);
                break;
            case ServiceEventTypes.ApprovalRequested:
                requested(happened.Approval!);
                break;
            case ServiceEventTypes.ApprovalAnswered:
                output.WriteLine($"Approval {happened.ApprovalId} {(happened.Approved == true ? "approved" : "denied")} by {happened.Client}.");
                break;
            case ServiceEventTypes.ApprovalExpired:
                output.WriteLine($"Approval {happened.ApprovalId} was not answered in time and counts as denied.");
                break;
            case ServiceEventTypes.RunEnded:
                ended(happened.Run, happened.Result!);
                break;
        }
    }

    /// <summary>
    /// Asks the user for an answer.
    /// </summary>
    public void Prompt(ApprovalInfo approval) => output.Write($"Approve {approval.Id} ({approval.Action})? [y/N] ");

    /// <summary>
    /// Says that an answer came too late.
    /// </summary>
    public void Late(ApprovalInfo approval) => output.WriteLine($"Approval {approval.Id} was decided already; the answer is not used.");

    /// <summary>
    /// Says that the user cannot answer any more.
    /// </summary>
    public void InputEnded() => output.WriteLine("The input ended, so every request for approval is denied from now on.");

    /// <summary>
    /// Says that the user asked to stop the run.
    /// </summary>
    public void Stopping(string run) => output.WriteLine($"Stopping {run}. The run ends at the next step of the agent.");

    private static string describe(TaskInfo task) =>
        task.Kind switch
        {
            "message" => string.Create(CultureInfo.InvariantCulture, $"message {task.Message} of conversation {task.Conversation}: {shorten(task.Text)}"),
            "coding" => $"coding task: {shorten(task.Text)}",
            "engineering" => $"engineering task '{task.Identifier}' ({task.EngineeringKind}): {shorten(task.Text)}",
            _ => $"continuation of the task '{task.Identifier}'",
        };

    // The user approves all of the request, so all of it is shown, with the whole difference of every file.
    private void requested(ApprovalInfo approval)
    {
        output.WriteLine($"Approval {approval.Id} requested: {approval.Action}: {indented(approval.Details)}");

        foreach (var change in approval.Changes)
        {
            output.WriteLine(margin + describe(change));

            if (change.Difference is null)
            {
                output.WriteLine(margin + "The difference of this file cannot be shown.");
            }
            else if (change.Difference.Length > 0)
            {
                output.WriteLine(margin + indented(change.Difference));
            }
        }

        output.WriteLine(margin + (approval.ExpiresAt is { } expires
            ? string.Create(CultureInfo.InvariantCulture, $"Without an answer it counts as denied at {expires.ToLocalTime():HH:mm:ss}.")
            : "It waits for an answer until the run stops."));
    }

    private void changed(ToolCallInfo? call)
    {
        if (call is null)
        {
            return;
        }

        foreach (var change in call.Changes)
        {
            output.WriteLine(margin + describe(change));
        }

        if (call.FurtherChanges > 0)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{margin}and {call.FurtherChanges} more changed file(s)"));
        }
    }

    private static string describe(ChangeInfo change)
    {
        var path = change.OldPath is null ? change.Path : $"{change.OldPath} -> {change.Path}";
        var lines = string.IsNullOrEmpty(change.Difference)
            ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $" (+{change.AddedLines} -{change.DeletedLines})");

        return $"{change.Type} {plain(path)}{lines}";
    }

    private void ended(string run, ResultInfo result)
    {
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Run {run} ended: {result.Status} after {result.Iterations} iteration(s)."));
        output.WriteLine(plain(result.Summary).ReplaceLineEndings());

        if (result.ChangedFiles is { } files)
        {
            changed(files);
        }

        if (result.Usage is { } usage)
        {
            var tokens = usage.TokensEstimated ? "tokens (estimated)" : "tokens";
            var cost = usage.Cost is { } value ? string.Create(CultureInfo.InvariantCulture, $"{value:0.####} {usage.Currency}") : "unknown cost";

            output.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"Usage: {usage.ModelCalls} model call(s), {usage.PromptTokens} + {usage.CompletionTokens} {tokens}, {cost}; "
                + $"{usage.ToolCalls} tool call(s), {usage.Commands} command(s); {usage.DurationSeconds:0.0} s."));
        }
    }

    private void changed(IReadOnlyList<string> files)
    {
        output.WriteLine(files.Count == 0 ? "No file changed." : string.Create(CultureInfo.InvariantCulture, $"Changed files ({files.Count}):"));

        foreach (var file in files.Take(mostChangedFiles))
        {
            // The agent knows that a command changed something and not always where.
            output.WriteLine(margin + (file.Length > 0 ? plain(file) : "a file whose path is not known"));
        }

        if (files.Count > mostChangedFiles)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{margin}and {files.Count - mostChangedFiles} more"));
        }
    }

    private static string shorten(string text)
    {
        var line = plain(text).ReplaceLineEndings(" ");

        return line.Length <= longestMessage ? line : line[..longestMessage] + "...";
    }

    private static string indented(string text) => plain(text).ReplaceLineEndings(Environment.NewLine + margin);

    // What a model or a tool wrote can hold the control sequences of a terminal, with which it could hide or change what the user reads.
    private static string plain(string text) =>
        controlCharacter().Replace(text, match => string.Create(CultureInfo.InvariantCulture, $"<U+{(int)match.Value[0]:X4}>"));

    // A carriage return belongs to the end of a line only before a line feed; alone it lets the line be written over.
    [GeneratedRegex(@"\r(?!\n)|[\p{Cc}-[\t\r\n]]", RegexOptions.CultureInvariant)]
    private static partial Regex controlCharacter();
}
