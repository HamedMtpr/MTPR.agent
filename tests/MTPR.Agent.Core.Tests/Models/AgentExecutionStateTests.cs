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
}
