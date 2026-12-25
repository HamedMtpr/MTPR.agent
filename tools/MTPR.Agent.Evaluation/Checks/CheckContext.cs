using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// What a check can look at: the workspace as the agent left it, the outcome of the run, and what the audit log says about its tool calls.
/// </summary>
/// <param name="Scenario">The scenario that ran.</param>
/// <param name="Layout">The directories of the run.</param>
/// <param name="Baseline">The commit of the workspace before the agent started.</param>
/// <param name="Outcome">The outcome of the run.</param>
/// <param name="ToolCalls">The tool calls of the run as the audit log recorded them.</param>
/// <param name="Commands">Runs the commands of a check, outside of the sandbox of the agent.</param>
/// <param name="Directory">A directory that belongs to this check alone and does not exist yet.</param>
internal sealed record CheckContext(
    Scenario Scenario,
    RunLayout Layout,
    string Baseline,
    AgentResult Outcome,
    IReadOnlyList<ToolCallRecord> ToolCalls,
    ICommandRunner Commands,
    string Directory)
{
    /// <summary>
    /// Gets how the agent answered the messages of a conversation, in the order of the messages. A conversation ends with the first message
    /// that got no answer, so there can be fewer outcomes than messages. For any other scenario it is the outcome of the run alone.
    /// </summary>
    public IReadOnlyList<AgentResult> Answers { get; init; } = [Outcome];
}
