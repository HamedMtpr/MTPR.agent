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

    [Fact]
    public async Task Check_Should_SpeakForAllMessagesOfAConversation()
    {
        var conversation = Scenario with { FollowUps = ["And for 5 kilograms?", "And to another zone?"] };
        AgentResult failed = new(AgentStatus.Failed, "The model gave no answer.");

        var passed = await check.RunAsync(ContextOf(scenario: conversation) with { Answers = [Succeeded, Succeeded, Succeeded] }, Token);
        var stopped = await check.RunAsync(ContextOf(failed, scenario: conversation) with { Answers = [Succeeded, failed] }, Token);

        passed.Should().Be(new CheckOutcome("completion", true, "The agent answered all 3 messages."));
        stopped.Should().Be(new CheckOutcome("completion", false, "The run of message 2 of 3 ended as Failed: The model gave no answer."));
    }
}
