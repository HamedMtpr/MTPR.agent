using System.Globalization;
using System.Text.RegularExpressions;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// Counts the rounds of verification of a run in its tool calls, and the model calls that they took. A round builds, runs every test and
/// reviews one state of the code, with the single tools or with one call of <c>verify_change</c>, whose steps are these calls: it starts with
/// the first of these calls and ends with its review. It counts when that review followed a build that passed and a run of every test
/// that passed, the latest of the round. A review without them reviewed what the round did not verify, and ends the round without counting it,
/// as a change before the review does, because the state that the round verified is gone.
/// A call that was refused ran nothing, a filtered test run verifies nothing, and a review that failed left no report: none of them is
/// the build, the run of every test or the review of a round. The model calls of a round are the model calls of the agent in which its calls
/// were made. A call of the host, such as the test run before an engineering task, or a step of a workflow belongs to no model call and to no round.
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
    /// <returns>
    /// The rounds whose review followed a build that passed and a run of every test that passed, and the model calls of the agent that they took.
    /// </returns>
    public static (int Rounds, int ModelCalls) Count(IReadOnlyList<ToolCallRecord> calls)
    {
        var rounds = 0;
        var modelCalls = 0;
        var run = string.Empty;
        Round? round = null;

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

            var succeeded = call.Status == ToolCallRecord.Succeeded;

            if (call.Access == write && succeeded)
            {
                // The state that the round verified is gone.
                round = null;
                continue;
            }

            // A call that was refused ran nothing, and a filtered test run verifies nothing.
            if (call.Status == ToolCallRecord.Refused || !(call.Tool is build or review || call.Tool == tests && !call.Filtered))
            {
                continue;
            }

            round ??= new();
            round.ModelCalls.Add(modelCall);

            switch (call.Tool)
            {
                case build:
                    round.Built = succeeded;
                    break;
                case tests:
                    round.Tested = succeeded;
                    break;
                default:
                    // A review that failed left no report, so the round goes on until one succeeds.
                    if (succeeded)
                    {
                        // A review that no build and no run of every test of its round came before verified nothing with them.
                        if (round.Built && round.Tested)
                        {
                            rounds++;
                            modelCalls += round.ModelCalls.Count;
                        }

                        round = null;
                    }

                    break;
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

    /// <summary>
    /// The round that is open: the model calls that made its calls, and how its latest build and its latest run of every test ended.
    /// </summary>
    private sealed class Round
    {
        public HashSet<string> ModelCalls { get; } = [];

        public bool Built { get; set; }

        public bool Tested { get; set; }
    }
}
