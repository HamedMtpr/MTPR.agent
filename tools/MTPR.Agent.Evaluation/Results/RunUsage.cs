using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// What a run used and where it went wrong on the way. A task that was continued counts with all of its runs.
/// </summary>
internal sealed record RunUsage
{
    /// <summary>
    /// Gets the iterations of the agent loop.
    /// </summary>
    public int Iterations { get; init; }

    /// <summary>
    /// Gets the model calls that were answered, including the calls of the independent reviewer.
    /// </summary>
    public int ModelCalls { get; init; }

    /// <summary>
    /// Gets the number of times a failed model call was tried again.
    /// </summary>
    public int Retries { get; init; }

    /// <summary>
    /// Gets the tokens that were sent to the model.
    /// </summary>
    public long PromptTokens { get; init; }

    /// <summary>
    /// Gets the tokens that the model generated.
    /// </summary>
    public long CompletionTokens { get; init; }

    /// <summary>
    /// Gets the prompt tokens that the service read from its cache, summed over the calls that reported them; <see langword="null"/> when no call did.
    /// </summary>
    public long? CachedPromptTokens { get; init; }

    /// <summary>
    /// Gets the completion tokens of the reasoning of the model, summed over the calls that reported them; <see langword="null"/> when no call did.
    /// </summary>
    public long? ReasoningTokens { get; init; }

    /// <summary>
    /// Gets the model calls of the independent reviewer, which are part of <see cref="ModelCalls"/>.
    /// </summary>
    public int ReviewModelCalls { get; init; }

    /// <summary>
    /// Gets the prompt and the completion tokens of the calls of the independent reviewer, which are part of the tokens of the run.
    /// </summary>
    public long ReviewTokens { get; init; }

    /// <summary>
    /// Gets a value indicating whether the tokens are estimates: the simulator answered, or a provider reported no usage.
    /// </summary>
    public bool TokensEstimated { get; init; }

    /// <summary>
    /// Gets the price of the tokens; <see langword="null"/> when no price is known.
    /// </summary>
    public decimal? Cost { get; init; }

    /// <summary>
    /// Gets the currency of the price.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// Gets the tool calls, including the calls that were not let through. A composite call, such as one of <c>verify_change</c>,
    /// counts with its steps and not by itself, so that both arms of a comparison count every build, test run and review once;
    /// one that ran no step, because it was refused, counts by itself.
    /// </summary>
    public int ToolCalls { get; init; }

    /// <summary>
    /// Gets the tool calls that ran and did not succeed.
    /// </summary>
    public int FailedToolCalls { get; init; }

    /// <summary>
    /// Gets the tool calls that were not let through: by the permissions, by the user, by a policy or by the sandbox.
    /// </summary>
    public int RefusedToolCalls { get; init; }

    /// <summary>
    /// Gets the tool calls that the agent could not read.
    /// </summary>
    public int UnreadableToolCalls { get; init; }

    /// <summary>
    /// Gets the answers without a tool call that the agent did not accept as final, because the task was not complete.
    /// </summary>
    public int RejectedAnswers { get; init; }

    /// <summary>
    /// Gets the runs of the task that went on with the text protocol, because the service refused the tools of their first request.
    /// </summary>
    public int FallbacksToText { get; init; }

    /// <summary>
    /// Gets the requests for approval that the permissions left to the user.
    /// </summary>
    public int Approvals { get; init; }

    /// <summary>
    /// Gets the rounds of verification: a build that passed, a run of every test that passed and a review of one state of the code,
    /// with the single tools or in one call of <c>verify_change</c>. A review that followed no such build and test run is no round.
    /// </summary>
    public int VerificationRounds { get; init; }

    /// <summary>
    /// Gets the model calls of the agent in which the rounds of verification made their calls.
    /// </summary>
    public int VerificationModelCalls { get; init; }

    /// <summary>
    /// Gets the seconds that the run took. With a responder this includes the time that the responder took to answer.
    /// </summary>
    public double DurationSeconds { get; init; }

    /// <summary>
    /// Gets the seconds that the model calls took.
    /// </summary>
    public double ModelSeconds { get; init; }

    /// <summary>
    /// Gets the seconds that the tool calls took.
    /// </summary>
    public double ToolSeconds { get; init; }

    /// <summary>
    /// Adds up what the runs of a task used.
    /// </summary>
    /// <param name="runs">The outcomes of the runs of the task, in their order.</param>
    /// <param name="audit">What the audit logs say about the model calls and the tool calls.</param>
    /// <param name="events">The execution log of the runs.</param>
    /// <param name="approvals">The number of requests that were left to the user.</param>
    /// <param name="simulated">Whether the provider simulator answered.</param>
    /// <returns>The usage.</returns>
    public static RunUsage Of(IReadOnlyList<AgentResult> runs, AuditFacts audit, EventRecorder events, int approvals, bool simulated)
    {
        // A task that ended before its loop started has no report.
        var reports = runs.Select(run => run.Report).OfType<RunReport>().ToList();
        decimal? cost = reports.Count > 0 && reports.TrueForAll(report => report.Cost is not null) ? reports.Sum(report => report.Cost!.Value) : null;

        var reviews = audit.ModelCalls.Where(call => call.Purpose == ModelCallPurposes.Review).ToList();
        var parents = audit.ToolCalls.Where(call => call.Parent is not null).Select(call => (call.Run, call.Parent)).ToHashSet();
        var toolCalls = audit.ToolCalls.Where(call => !call.Composite || !parents.Contains((call.Run, call.Id))).ToList();
        var (rounds, roundModelCalls) = VerificationCounter.Count(audit.ToolCalls);

        return new()
        {
            Iterations = runs.Sum(run => run.Iterations),
            ModelCalls = reports.Sum(report => report.ModelCalls),
            Retries = reports.Sum(report => report.ModelRetries),
            PromptTokens = reports.Sum(report => report.PromptTokens),
            CompletionTokens = reports.Sum(report => report.CompletionTokens),
            CachedPromptTokens = sumOfKnown(audit.ModelCalls.Select(call => call.CachedPromptTokens)),
            ReasoningTokens = sumOfKnown(audit.ModelCalls.Select(call => call.ReasoningTokens)),
            ReviewModelCalls = reviews.Count,
            ReviewTokens = reviews.Sum(call => (long)call.PromptTokens + call.CompletionTokens),
            TokensEstimated = simulated || reports.Exists(report => report.TokensAreEstimated),
            Cost = cost,
            Currency = cost is null ? null : reports[0].Currency,
            ToolCalls = toolCalls.Count,
            FailedToolCalls = toolCalls.Count(call => call.Status == ToolCallRecord.Failed),
            RefusedToolCalls = toolCalls.Count(call => call.Status == ToolCallRecord.Refused),
            UnreadableToolCalls = events.UnreadableToolCalls,
            RejectedAnswers = events.RejectedAnswers,
            FallbacksToText = events.FallbacksToText,
            Approvals = approvals,
            VerificationRounds = rounds,
            VerificationModelCalls = roundModelCalls,
            DurationSeconds = seconds(reports.Sum(report => report.Duration.TotalSeconds)),
            ModelSeconds = seconds(reports.Sum(report => report.ModelDuration.TotalSeconds)),
            ToolSeconds = seconds(reports.Sum(report => report.ToolDuration.TotalSeconds)),
        };
    }

    private static double seconds(double value) => Math.Round(value, 1);

    // What a provider does not report is unknown, not zero: a sum of the calls that reported it, or nothing when none did.
    private static long? sumOfKnown(IEnumerable<int?> values)
    {
        var known = values.OfType<int>().ToList();

        return known.Count == 0 ? null : known.Sum(value => (long)value);
    }
}
