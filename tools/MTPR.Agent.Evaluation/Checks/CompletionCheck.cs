using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// The check that every scenario has: the agent ended the run as completed, and in a conversation the run of every message. A run completes
/// only when the criteria of the agent are met, so this is what the agent established and not what the model said.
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
        var conversation = context.Scenario.IsConversation;

        // The first message without an answer ends a conversation, so its last outcome speaks for all of its messages.
        if (outcome.Status == AgentStatus.Succeeded)
        {
            return Task.FromResult(Outcome(
                true,
                conversation ? $"The agent answered all {context.Answers.Count} messages." : "The agent completed the task."));
        }

        var run = conversation ? $"The run of message {context.Answers.Count} of {context.Scenario.Messages.Count}" : "The run";

        return Task.FromResult(Outcome(false, $"{run} ended as {outcome.Status}: {Texts.Shorten(outcome.Summary, longestSummary)}"));
    }
}
