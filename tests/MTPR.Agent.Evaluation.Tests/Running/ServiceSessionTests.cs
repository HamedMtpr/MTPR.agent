using MTPR.Agent.Client;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Running;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Running;

public sealed class ServiceSessionTests : UnitTest
{
    [Fact]
    public void ResultOf_Should_TurnTheEndOfARunIntoTheResultOfTheAgent_WithWhatItUsed()
    {
        UsageInfo usage = new(12.5, 10, 2, 0.5, 4, 1, 1200, 300, TokensEstimated: true, Cost: 0.25m, "USD", ToolCalls: 3, Commands: 1);

        var actual = ServiceSession.ResultOf(new("resourceLimitReached", "The limit was reached.", 6, usage));

        actual.Status.Should().Be(AgentStatus.ResourceLimitReached);
        actual.Summary.Should().Be("The limit was reached.");
        actual.Iterations.Should().Be(6);
        actual.Report.Should().BeEquivalentTo(new
        {
            Duration = TimeSpan.FromSeconds(12.5),
            ModelCalls = 4,
            ModelRetries = 1,
            ModelDuration = TimeSpan.FromSeconds(10),
            PromptTokens = 1200L,
            CompletionTokens = 300L,
            Cost = (decimal?)0.25m,
            Currency = "USD",
            ToolCalls = 3,
            ToolDuration = TimeSpan.FromSeconds(2),
            Commands = 1,
            CommandDuration = TimeSpan.FromSeconds(0.5),
            TokensAreEstimated = true,
        });
    }

    [Fact]
    public void ResultOf_Should_HaveNoReport_WhenTheRunReportedNothing()
    {
        var actual = ServiceSession.ResultOf(new("failed", "The task has no checkpoint.", 0, null));

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "The task has no checkpoint."));
    }
}
