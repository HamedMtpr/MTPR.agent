using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class AnswerCheckTests : CheckTest
{
    private Scenario conversation => Scenario with { FollowUps = ["And for 5 kilograms?", "And to another zone?"] };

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
    public async Task Check_Should_LookAtTheAnswerToTheMessageThatItNames()
    {
        AgentResult first = new(AgentStatus.Succeeded, "It costs 17.83.", 2);
        var context = ContextOf(scenario: conversation) with { Answers = [first, Succeeded] };

        var passed = await new AnswerCheck { Message = 1, Contains = ["17.83"] }.RunAsync(context, Token);
        var failed = await new AnswerCheck { Message = 2, Contains = ["42", "17.83"] }.RunAsync(context, Token);
        var last = await new AnswerCheck { Contains = ["42"] }.RunAsync(context, Token);

        passed.Should().Be(new CheckOutcome("answer", true, "The answer to message 1 names what the check expects."));
        failed.Should().Be(new CheckOutcome("answer", false, "The answer to message 2 does not name '17.83'."));
        last.Should().Be(new CheckOutcome("answer", true, "The answer names what the check expects."), "a check that names no message looks at the last answer");
    }

    [Fact]
    public async Task Check_Should_Fail_WhenTheMessageGotNoAnswer()
    {
        // The second message failed, so the user did not send the third one.
        AgentResult failed = new(AgentStatus.Failed, "Language model call failed with status 429 after 42 seconds.");
        var context = ContextOf(failed, scenario: conversation) with { Answers = [Succeeded, failed] };

        var second = await new AnswerCheck { Message = 2, Contains = ["42"] }.RunAsync(context, Token);
        var third = await new AnswerCheck { Message = 3, Contains = ["42"] }.RunAsync(context, Token);

        second.Should().Be(new CheckOutcome("answer", false, "Message 2 got no answer."));
        third.Should().Be(new CheckOutcome("answer", false, "Message 3 got no answer."));
    }

    [Fact]
    public void Problem_Should_BeReported_WhenNothingIsExpected()
    {
        new AnswerCheck().Problem(Scenario).Should().Be("names no text that the answer has to contain.");
        new AnswerCheck { Contains = ["42", " "] }.Problem(Scenario).Should().Be("names no text that the answer has to contain.");
        new AnswerCheck { Contains = ["42"] }.Problem(Scenario).Should().BeNull();
    }

    [Fact]
    public void Problem_Should_BeReported_WhenTheUserDoesNotSendTheMessage()
    {
        new AnswerCheck { Message = 0, Contains = ["42"] }.Problem(conversation).Should().Be("looks at message 0, and the user of the scenario sends 3.");
        new AnswerCheck { Message = 4, Contains = ["42"] }.Problem(conversation).Should().Be("looks at message 4, and the user of the scenario sends 3.");
        new AnswerCheck { Message = 1, Contains = ["42"] }.Problem(conversation).Should().BeNull();
        new AnswerCheck { Message = 3, Contains = ["42"] }.Problem(conversation).Should().BeNull();
    }
}
