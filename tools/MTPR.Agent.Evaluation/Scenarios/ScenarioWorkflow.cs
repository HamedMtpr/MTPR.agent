using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Workflows;

namespace MTPR.Agent.Evaluation.Scenarios;

/// <summary>
/// A workflow of the agent that does the routine of a scenario without a model, as the other arm of a comparison with the agent.
/// Its runs follow each other in one workspace, and each one is expected to end as the repository says it must.
/// </summary>
internal sealed record ScenarioWorkflow
{
    /// <summary>
    /// Gets the name of the workflow, one of <see cref="WorkflowNames.All"/>.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the runs of the workflow, in their order.
    /// </summary>
    public IReadOnlyList<WorkflowRun> Runs { get; init; } = [];

    /// <summary>
    /// Says what is wrong with the workflow as it is written in a scenario.
    /// </summary>
    /// <returns>The problems; none for a workflow that can run.</returns>
    public IEnumerable<string> Problems()
    {
        if (!WorkflowNames.All.Contains(Name, StringComparer.Ordinal))
        {
            yield return $"names the workflow '{Name}', which does not exist. The workflows are {Texts.Quote(WorkflowNames.All)}.";
        }

        if (Runs.Count == 0)
        {
            yield return "has a workflow without a run.";
        }

        if (Runs.Any(run => string.IsNullOrWhiteSpace(run.Input)))
        {
            yield return "has a run of its workflow without an input.";
        }

        if (Runs.Any(run => run.Expect is not (AgentStatus.Succeeded or AgentStatus.Failed)))
        {
            yield return "expects a run of its workflow to end otherwise than as succeeded or as failed, which is all that a workflow tells.";
        }
    }
}

/// <summary>
/// One run of the workflow of a scenario.
/// </summary>
/// <param name="Input">The input of the run, such as the name of a module.</param>
/// <param name="Expect">How the run has to end: succeeded or failed.</param>
internal sealed record WorkflowRun(string Input, AgentStatus Expect);
