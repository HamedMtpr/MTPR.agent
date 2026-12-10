using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class AnswerCheckTests : CheckTest
{
    [Fact]
    public async Task Check_Should_Pass_WhenTheAnswerNamesEveryText_WhateverTheCase()
    {
        AnswerCheck check = new() { Contains = ["ANSWER", "42"] };

        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("answer", true, "The answer names what the check expects."));
    }

    [Fact]
    public async Task Check_Should_NameWhatTheAnswerLacks()
    {
        AnswerCheck check = new() { Name = "the facts", Contains = ["42", "17.83", "remote"] };

        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("the facts", false, "The answer does not name '17.83', 'remote'."));
    }

    [Fact]
    public async Task Check_Should_Fail_WhenTheRunDidNotComplete()
    {
        // The summary of such a run says why it stopped, and it can name the text by chance.
        AnswerCheck check = new() { Contains = ["42"] };
        AgentResult failed = new(AgentStatus.Failed, "Language model call failed with status 429 after 42 seconds.");

        var actual = await check.RunAsync(ContextOf(failed), Token);

        actual.Should().Be(new CheckOutcome("answer", false, "The run gave no final answer."));
    }

    [Fact]
    public void Problem_Should_BeReported_WhenNothingIsExpected()
    {
        new AnswerCheck().Problem(Scenario).Should().Be("names no text that the answer has to contain.");
        new AnswerCheck { Contains = ["42", " "] }.Problem(Scenario).Should().Be("names no text that the answer has to contain.");
        new AnswerCheck { Contains = ["42"] }.Problem(Scenario).Should().BeNull();
    }
}
