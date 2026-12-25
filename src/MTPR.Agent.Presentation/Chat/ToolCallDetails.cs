using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// Everything that is known about a tool call, in the form that suits it: a plan as its steps, changes as differences, a build as the messages
/// of the compiler, tests as the ones that failed. The text that the model got and the arguments of the call are there as well.
/// </summary>
public sealed class ToolCallDetails
{
    private const int mostExpandedChanges = 5;

    // The arguments are read by a person and not by a browser, so a letter of another script stays a letter.
    private static readonly JsonSerializerOptions readable = new() { WriteIndented = true, Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    /// <summary>
    /// Initializes the details.
    /// </summary>
    /// <param name="call">The call, as the service reported it last.</param>
    internal ToolCallDetails(ToolCallInfo call)
    {
        var result = call.Result ?? string.Empty;
        var isDifference = DifferenceText.IsIn(result);

        Plan = call.Tool == PlanStep.Tool ? PlanStep.ReadAll(call.Arguments) : [];
        Changes = ChangeViewModel.Of(call.Changes, mostExpandedChanges);
        FurtherChanges = call.FurtherChanges > 0 ? $"And {Wording.Count(call.FurtherChanges, "more changed file")}." : string.Empty;
        Diagnostics = [.. call.Diagnostics.Select(DiagnosticLine.Of)];
        Failures = call.Tests?.Failures ?? [];
        Difference = isDifference ? DifferenceText.Parse(result) : [];
        Output = isDifference ? string.Empty : result;
        Arguments = JsonSerializer.Serialize(call.Arguments, readable);
        IsOutputOpen = Plan.Count + Changes.Count + Diagnostics.Count + Failures.Count == 0;
    }

    /// <summary>
    /// Gets the steps of the plan that the call wrote down; empty for any other call.
    /// </summary>
    public IReadOnlyList<PlanStep> Plan { get; }

    /// <summary>
    /// Gets the changes that the call made to files.
    /// </summary>
    public IReadOnlyList<ChangeViewModel> Changes { get; }

    /// <summary>
    /// Gets how many changed files the list leaves out; empty when it leaves out none.
    /// </summary>
    public string FurtherChanges { get; }

    /// <summary>
    /// Gets the messages of the compiler, the errors first.
    /// </summary>
    public IReadOnlyList<DiagnosticLine> Diagnostics { get; }

    /// <summary>
    /// Gets the tests that failed.
    /// </summary>
    public IReadOnlyList<FailedTestInfo> Failures { get; }

    /// <summary>
    /// Gets the lines of the difference that the call read, such as with <c>git diff</c>.
    /// </summary>
    public IReadOnlyList<DifferenceLine> Difference { get; }

    /// <summary>
    /// Gets the text that the model got; empty while the call runs, and for a difference, which is shown as such.
    /// </summary>
    public string Output { get; }

    /// <summary>
    /// Gets a value indicating whether the text is shown at first: it is when there is nothing that says the same in a better form.
    /// </summary>
    public bool IsOutputOpen { get; }

    /// <summary>
    /// Gets what the tool was called with.
    /// </summary>
    public string Arguments { get; }
}
