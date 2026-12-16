using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// Looks for facts in the final answer of the run. It is the check of a question: the answer is what the task asks for,
/// and the facts are such that only reading the repository yields them.
/// </summary>
internal sealed record AnswerCheck : ScenarioCheck
{
    /// <summary>
    /// Gets the texts that the answer has to contain, whatever their case.
    /// </summary>
    public IReadOnlyList<string> Contains { get; init; } = [];

    /// <inheritdoc />
    protected override string DefaultName => "answer";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario) =>
        Contains.Count == 0 || Contains.Any(string.IsNullOrWhiteSpace) ? "names no text that the answer has to contain." : null;

    /// <inheritdoc />
    public override Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        // The summary of a run that did not complete says why it stopped, and is not an answer.
        if (context.Outcome.Status != AgentStatus.Succeeded)
        {
            return Task.FromResult(Outcome(false, "The run gave no final answer."));
        }

        var missing = Contains.Where(text => !context.Outcome.Summary.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();

        return Task.FromResult(missing.Count == 0
            ? Outcome(true, "The answer names what the check expects.")
            : Outcome(false, $"The answer does not name {Texts.Quote(missing)}."));
    }
}
