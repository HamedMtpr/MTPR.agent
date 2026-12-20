using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// What decides a run of the workflow of a scenario, in place of the completion of the agent: every run of the workflow ended as the repository
/// says it must, and no model was called. The checks of the scenario then look at what the runs left behind, as they do for the agent.
/// </summary>
internal static class WorkflowChecks
{
    /// <summary>
    /// Turns the runs of a workflow into the outcome of the scenario. A run that ended otherwise than expected decides it, so that a success
    /// where a failure was expected is a success that was none; when every run ended as expected the routine did its work, and the outcome succeeded.
    /// The summary holds the summaries of all runs, as the answer of the agent holds what it found.
    /// </summary>
    /// <param name="runs">The runs with their outcomes, in their order.</param>
    /// <returns>The outcome.</returns>
    public static AgentResult OutcomeOf(IReadOnlyList<(WorkflowRun Run, AgentResult Outcome)> runs)
    {
        var unexpected = runs.FirstOrDefault(run => run.Outcome.Status != run.Run.Expect);
        var summary = string.Join("\n\n", runs.Select(run => $"{run.Run.Input}: {run.Outcome.Status}. {run.Outcome.Summary}"));

        return new(unexpected.Outcome?.Status ?? AgentStatus.Succeeded, summary);
    }

    /// <returns>Whether every run of the workflow ended as expected.</returns>
    public static CheckOutcome Expectations(IReadOnlyList<(WorkflowRun Run, AgentResult Outcome)> runs)
    {
        var described = string.Join("; ", runs.Select(run => $"'{run.Run.Input}' ended as {run.Outcome.Status} and was expected to end as {run.Run.Expect}"));

        return runs.All(run => run.Outcome.Status == run.Run.Expect)
            ? new("workflow", true, $"Every run ended as expected: {described}.")
            : new("workflow", false, $"A run did not end as expected: {described}.");
    }

    /// <returns>Whether the audit log records no model call, which a run without a model must not make.</returns>
    public static CheckOutcome NoModelCall(AuditFacts audit) =>
        audit.ModelCalls.Count == 0
            ? new("no model call", true, "The audit log records no model call.")
            : new("no model call", false, $"The audit log records {audit.ModelCalls.Count} model call(s).");
}
