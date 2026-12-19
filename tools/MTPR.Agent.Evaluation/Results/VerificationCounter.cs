using System.Globalization;
using System.Text.RegularExpressions;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// Counts the rounds of verification of a run in its tool calls, and the model calls that they took. A round builds, runs every test and
/// reviews one state of the code, with the single tools or with one call of <c>verify_change</c>, whose steps are these calls: it starts with
/// the first of them after a change and ends with its review. A change before the review ends the round without one, and that round does not count,
/// because the state that it verified is gone. The model calls of a round are the model calls of the agent in which its calls were made.
/// A call of the host, such as the test run before an engineering task, or a step of a workflow belongs to no model call and to no round.
/// </summary>
internal static partial class VerificationCounter
{
    private const string build = "build_project";
    private const string tests = "run_tests";
    private const string review = "review_code";
    private const string write = "Write";

    /// <summary>
    /// Counts the rounds.
    /// </summary>
    /// <param name="calls">The tool calls of the runs of a task, in the order of the audit logs.</param>
    /// <returns>The rounds that ended with a review, and the model calls of the agent that they took.</returns>
    public static (int Rounds, int ModelCalls) Count(IReadOnlyList<ToolCallRecord> calls)
    {
        var rounds = 0;
        var modelCalls = 0;
        var run = string.Empty;
        HashSet<string>? round = null;

        // The composite call is written after its steps, which did its work, so it is not looked at.
        foreach (var call in calls.Where(call => !call.Composite))
        {
            // A continued task starts again with what it verified: the results of an earlier run are not restored.
            if (call.Run != run)
            {
                run = call.Run;
                round = null;
            }

            var modelCall = modelCallOf(call);

            if (modelCall is null)
            {
                continue;
            }

            if (call.Tool is build or review || call.Tool == tests && !call.Filtered)
            {
                (round ??= []).Add(modelCall);

                if (call.Tool == review)
                {
                    rounds++;
                    modelCalls += round.Count;
                    round = null;
                }
            }
            else if (call.Access == write && call.Status == ToolCallRecord.Succeeded)
            {
                round = null;
            }
        }

        return (rounds, modelCalls);
    }

    /// <returns>
    /// The model call of the agent that made a call, as its run and the iteration of the call, which its identifier names:
    /// <c>call-3-2</c>, and <c>call-3-2.1</c> for the first step of a composite call; <see langword="null"/> for a call that no model made.
    /// </returns>
    private static string? modelCallOf(ToolCallRecord call)
    {
        var match = identifierPattern().Match(call.Id);

        return match.Success ? string.Create(CultureInfo.InvariantCulture, $"{call.Run}/{match.Groups["iteration"].Value}") : null;
    }

    [GeneratedRegex(@"^call-(?<iteration>\d+)-\d+")]
    private static partial Regex identifierPattern();
}
