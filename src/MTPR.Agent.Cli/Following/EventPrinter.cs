using System.Globalization;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Following;

/// <summary>
/// Shows the events of a run as lines of text. The steps that every model call and every tool call takes say nothing that the lines
/// after them do not say, so they are left out.
/// </summary>
/// <param name="output">Receives the lines.</param>
internal sealed class EventPrinter(TextWriter output)
{
    private const int longestMessage = 300;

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
                break;
            case ServiceEventTypes.ApprovalRequested:
                output.WriteLine(requested(happened.Approval!));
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
            "coding" => $"coding task: {shorten(task.Text)}",
            "engineering" => $"engineering task '{task.Identifier}' ({task.EngineeringKind}): {shorten(task.Text)}",
            _ => $"continuation of the task '{task.Identifier}'",
        };

    private static string requested(ApprovalInfo approval)
    {
        var until = approval.ExpiresAt is { } expires
            ? string.Create(CultureInfo.InvariantCulture, $"Without an answer it counts as denied at {expires.ToLocalTime():HH:mm:ss}.")
            : "It waits for an answer until the run stops.";

        return $"Approval {approval.Id} requested: {approval.Action}: {shorten(approval.Details)} {until}";
    }

    private void ended(string run, ResultInfo result)
    {
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Run {run} ended: {result.Status} after {result.Iterations} iteration(s)."));
        output.WriteLine(result.Summary);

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

    private static string shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ");

        return line.Length <= longestMessage ? line : line[..longestMessage] + "...";
    }
}
