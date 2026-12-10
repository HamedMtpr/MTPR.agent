using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.Evaluation.Tests.TestDoubles;

namespace MTPR.Agent.Evaluation.Tests.Checks;

/// <summary>
/// Base of the tests of the checks. A check gets a run whose workspace the test writes.
/// </summary>
public abstract class CheckTest : EvaluationTest
{
    private protected static readonly AgentResult Succeeded = new(AgentStatus.Succeeded, "The answer is 42.", 3);

    private protected RunLayout Layout => new(PathOf("run"));

    private protected Scenario Scenario => new() { Name = "sample", Directory = PathOf("scenarios", "sample"), Target = "tests/App.Tests.csproj" };

    /// <returns>What a check of the run of the test can look at.</returns>
    private protected CheckContext ContextOf(
        AgentResult? outcome = null,
        IReadOnlyList<ToolCallRecord>? toolCalls = null,
        ICommandRunner? commands = null,
        Scenario? scenario = null) =>
        new(
            scenario ?? Scenario,
            Layout,
            "baseline-commit",
            outcome ?? Succeeded,
            toolCalls ?? [],
            commands ?? new ScriptedCommandRunner(_ => new CommandResult(0, string.Empty)),
            PathOf("run", "checks", "1"));

    /// <summary>
    /// Writes a file of the workspace of the run.
    /// </summary>
    private protected void WriteWorkspace(string path, string content) => Write($"run/workspace/{path}", content);
}
