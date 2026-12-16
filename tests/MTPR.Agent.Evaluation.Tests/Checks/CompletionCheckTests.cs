using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class CompletionCheckTests : CheckTest
{
    private readonly CompletionCheck check = new();

    [Fact]
    public async Task Check_Should_Pass_WhenTheAgentCompletedTheTask()
    {
        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("completion", true, "The agent completed the task."));
        check.Problem(Scenario).Should().BeNull();
    }

    [Fact]
    public async Task Check_Should_SayHowTheRunEnded_WhenTheAgentDidNotCompleteTheTask()
    {
        AgentResult stopped = new(AgentStatus.IterationLimitReached, "Stopped after 40 iterations\nwithout completing the task.", 40);

        var actual = await check.RunAsync(ContextOf(stopped), Token);

        actual.Should().Be(new CheckOutcome(
            "completion",
            false,
            "The run ended as IterationLimitReached: Stopped after 40 iterations without completing the task."));
    }
}
