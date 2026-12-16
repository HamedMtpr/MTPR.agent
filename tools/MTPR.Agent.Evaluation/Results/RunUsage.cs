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
    /// Gets the tool calls, including the calls that were not let through.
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
    /// Gets the requests for approval that the permissions left to the user.
    /// </summary>
    public int Approvals { get; init; }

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
    /// <param name="audit">What the audit logs say about the tool calls.</param>
    /// <param name="events">The execution log of the runs.</param>
    /// <param name="approvals">The number of requests that were left to the user.</param>
    /// <param name="simulated">Whether the provider simulator answered.</param>
    /// <returns>The usage.</returns>
    public static RunUsage Of(IReadOnlyList<AgentResult> runs, AuditFacts audit, EventRecorder events, int approvals, bool simulated)
    {
        // A task that ended before its loop started has no report.
        var reports = runs.Select(run => run.Report).OfType<RunReport>().ToList();
        decimal? cost = reports.Count > 0 && reports.TrueForAll(report => report.Cost is not null) ? reports.Sum(report => report.Cost!.Value) : null;

        return new()
        {
            Iterations = runs.Sum(run => run.Iterations),
            ModelCalls = reports.Sum(report => report.ModelCalls),
            Retries = reports.Sum(report => report.ModelRetries),
            PromptTokens = reports.Sum(report => report.PromptTokens),
            CompletionTokens = reports.Sum(report => report.CompletionTokens),
            TokensEstimated = simulated || reports.Exists(report => report.TokensAreEstimated),
            Cost = cost,
            Currency = cost is null ? null : reports[0].Currency,
            ToolCalls = audit.ToolCalls.Count,
            FailedToolCalls = audit.ToolCalls.Count(call => call.Status == ToolCallRecord.Failed),
            RefusedToolCalls = audit.ToolCalls.Count(call => call.Status == ToolCallRecord.Refused),
            UnreadableToolCalls = events.UnreadableToolCalls,
            RejectedAnswers = events.RejectedAnswers,
            Approvals = approvals,
            DurationSeconds = seconds(reports.Sum(report => report.Duration.TotalSeconds)),
            ModelSeconds = seconds(reports.Sum(report => report.ModelDuration.TotalSeconds)),
            ToolSeconds = seconds(reports.Sum(report => report.ToolDuration.TotalSeconds)),
        };
    }

    private static double seconds(double value) => Math.Round(value, 1);
}
