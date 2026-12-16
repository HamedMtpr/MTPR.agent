using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// The check that every scenario has: the agent ended the run as completed. A run completes only when the criteria of the agent are met,
/// so this is what the agent established and not what the model said.
/// </summary>
internal sealed record CompletionCheck : ScenarioCheck
{
    private const int longestSummary = 300;

    /// <inheritdoc />
    protected override string DefaultName => "completion";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario) => null;

    /// <inheritdoc />
    public override Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        var outcome = context.Outcome;

        return Task.FromResult(outcome.Status == AgentStatus.Succeeded
            ? Outcome(true, "The agent completed the task.")
            : Outcome(false, $"The run ended as {outcome.Status}: {Texts.Shorten(outcome.Summary, longestSummary)}"));
    }
}
