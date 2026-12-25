using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// Looks for facts in the final answer of the run, or in the answer to one message of a conversation. It is the check of a question:
/// the answer is what the task asks for, and the facts are such that only reading the repository yields them.
/// </summary>
internal sealed record AnswerCheck : ScenarioCheck
{
    /// <summary>
    /// Gets the texts that the answer has to contain, whatever their case.
    /// </summary>
    public IReadOnlyList<string> Contains { get; init; } = [];

    /// <summary>
    /// Gets the message of a conversation whose answer is looked at, starting with 1 for the task; the last message when omitted.
    /// </summary>
    public int? Message { get; init; }

    /// <inheritdoc />
    protected override string DefaultName => "answer";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario)
    {
        if (Contains.Count == 0 || Contains.Any(string.IsNullOrWhiteSpace))
        {
            return "names no text that the answer has to contain.";
        }

        return Message < 1 || Message > scenario.Messages.Count
            ? $"looks at message {Message}, and the user of the scenario sends {scenario.Messages.Count}."
            : null;
    }

    /// <inheritdoc />
    public override Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        var outcome = Message is { } number ? context.Answers.ElementAtOrDefault(number - 1) : context.Outcome;

        // The summary of a run that did not complete says why it stopped, and is not an answer.
        if (outcome is not { Status: AgentStatus.Succeeded })
        {
            return Task.FromResult(Outcome(false, Message is null ? "The run gave no final answer." : $"Message {Message} got no answer."));
        }

        var answer = Message is null ? "The answer" : $"The answer to message {Message}";
        var missing = Contains.Where(text => !outcome.Summary.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();

        return Task.FromResult(missing.Count == 0
            ? Outcome(true, $"{answer} names what the check expects.")
            : Outcome(false, $"{answer} does not name {Texts.Quote(missing)}."));
    }
}
