using System.Globalization;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// Says what came of a tool call in a few words, such as <c>1 of 6 tests failed</c>, so that the user has to open only the calls that matter.
/// </summary>
internal static class ToolCallNote
{
    /// <summary>
    /// Describes what came of a call.
    /// </summary>
    /// <param name="call">The call, after it ended.</param>
    /// <param name="state">How it ended.</param>
    /// <returns>The words; empty when there is nothing to say but that the tool did its work.</returns>
    public static string Of(ToolCallInfo call, ToolCallState state)
    {
        List<string> notes = [];

        if (call.Tests is { } tests)
        {
            notes.Add(noteOf(tests));
        }

        if (call.Diagnostics.Count > 0)
        {
            notes.Add(noteOf(call.Diagnostics));
        }

        if (call.Changes.Count > 0)
        {
            notes.Add(noteOf(call.Changes, call.FurtherChanges));
        }

        var steps = call.Tool == PlanStep.Tool ? PlanStep.ReadAll(call.Arguments) : [];

        // A plan that could not be read has no steps, and then the tool says what is wrong with it.
        if (steps.Count > 0)
        {
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"{steps.Count(step => step.IsDone)} of {Wording.Count(steps.Count, "step")} done"));
        }

        // What went wrong is said by the tool itself, unless the numbers say it already.
        if (state != ToolCallState.Succeeded && notes.Count == 0)
        {
            notes.Add(Wording.FirstLine(call.Result ?? string.Empty));
        }

        return string.Join(", ", notes);
    }

    /// <summary>
    /// Writes how many lines a change added and deleted, such as <c>+3 -1</c>.
    /// </summary>
    /// <param name="added">The number of new lines.</param>
    /// <param name="deleted">The number of lines that are gone.</param>
    /// <returns>The words.</returns>
    public static string SizeOf(int added, int deleted) => string.Create(CultureInfo.InvariantCulture, $"+{added:N0} -{deleted:N0}");

    private static string noteOf(TestsInfo tests)
    {
        var skipped = tests.Skipped > 0 ? string.Create(CultureInfo.InvariantCulture, $", {tests.Skipped:N0} skipped") : string.Empty;

        return tests switch
        {
            { Executed: 0 } => $"No test ran{skipped}",
            { Failed: 0 } => $"{Wording.Count(tests.Executed, "test")} passed{skipped}",
            _ => string.Create(CultureInfo.InvariantCulture, $"{tests.Failed:N0} of {Wording.Count(tests.Executed, "test")} failed{skipped}"),
        };
    }

    private static string noteOf(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        var errors = diagnostics.Count(diagnostic => diagnostic.Severity == "error");
        var warnings = diagnostics.Count - errors;

        return (errors, warnings) switch
        {
            (_, 0) => Wording.Count(errors, "error"),
            (0, _) => Wording.Count(warnings, "warning"),
            _ => $"{Wording.Count(errors, "error")}, {Wording.Count(warnings, "warning")}",
        };
    }

    private static string noteOf(IReadOnlyList<ChangeInfo> changes, int furtherChanges)
    {
        var size = SizeOf(changes.Sum(change => change.AddedLines), changes.Sum(change => change.DeletedLines));

        // The lines of the changes that are left out are not known.
        return changes.Count == 1 && furtherChanges == 0
            ? size
            : $"{Wording.Count(changes.Count + furtherChanges, "file")}, {(furtherChanges == 0 ? string.Empty : "more than ")}{size}";
    }
}
