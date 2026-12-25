using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models;

public sealed class AgentExecutionStateTests : UnitTest
{
    [Fact]
    public void State_Should_StartInTheTextProtocol_UnlessToldOtherwise()
    {
        new AgentExecutionState(new Conversation()).ToolCalls.Should().Be(ToolCallForm.Text);
        new AgentExecutionState(new Conversation(), ToolCallForm.Auto).ToolCalls.Should().Be(ToolCallForm.Auto);
    }

    [Fact]
    public void FallBackToText_Should_GoOnInTheTextProtocol_WithTheConversationThatContinuesTheRun()
    {
        var state = new AgentExecutionState(new Conversation("native"), ToolCallForm.Auto);
        var restarted = new Conversation("text");

        state.FallBackToText(restarted);

        state.ToolCalls.Should().Be(ToolCallForm.Text);
        state.Conversation.Should().BeSameAs(restarted);
    }

    [Fact]
    public void FallBackToText_Should_Throw_When_TheConversationIsMissing()
    {
        var act = () => new AgentExecutionState(new Conversation(), ToolCallForm.Auto).FallBackToText(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void RecordAnswer_Should_AddTheTokens_AndKnowThatTheModelAnswered()
    {
        var state = new AgentExecutionState(new Conversation());

        state.ModelAnswered.Should().BeFalse();
        state.RecordAnswer(null);
        state.ModelAnswered.Should().BeTrue();
        state.RecordAnswer(new TokenUsage(3, 5));
        state.RecordAnswer(new TokenUsage(10, 20));

        state.Usage.Should().Be(new TokenUsage(13, 25));
    }

    [Fact]
    public void Next_Should_KeepHowTheConversationGoesOn_AndStartEveryCountAgain()
    {
        var state = new AgentExecutionState(new Conversation("first"), ToolCallForm.Native, "the context");
        var continued = new Conversation("second");

        state.BeginIteration();
        state.RecordAnswer(new TokenUsage(3, 5));
        state.RecordToolCall();
        state.RecordIterationOutcome(false);

        var actual = state.Next(continued);

        actual.Conversation.Should().BeSameAs(continued);
        actual.ToolCalls.Should().Be(ToolCallForm.Native);
        actual.Context.Should().Be("the context");
        actual.ModelAnswered.Should().BeTrue();
        actual.Iteration.Should().Be(0);
        actual.ToolCallCount.Should().Be(0);
        actual.ConsecutiveFailures.Should().Be(0);
        actual.Usage.Should().Be(new TokenUsage(0, 0));
    }

    [Fact]
    public void Next_Should_Throw_When_TheConversationIsMissing()
    {
        var act = () => new AgentExecutionState(new Conversation()).Next(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
