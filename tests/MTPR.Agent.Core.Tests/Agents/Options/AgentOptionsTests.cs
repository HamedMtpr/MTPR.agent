using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Options;

public sealed class AgentOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_ApplyDefaults()
    {
        var actual = new AgentOptions("m");

        actual.Model.Should().Be("m");
        actual.MaxIterations.Should().Be(AgentOptions.DefaultMaxIterations);
        actual.MaxConsecutiveFailures.Should().Be(AgentOptions.DefaultMaxConsecutiveFailures);
        actual.MaxConversationCharacters.Should().BeNull();
        actual.ToolCalls.Should().Be(AgentOptions.DefaultToolCalls);
    }

    [Theory]
    [InlineData(ToolCallForm.Text)]
    [InlineData(ToolCallForm.Native)]
    [InlineData(ToolCallForm.Auto)]
    public void Constructor_Should_KeepTheFormOfTheToolCalls(ToolCallForm form)
    {
        var actual = new AgentOptions("m", toolCalls: form);

        actual.ToolCalls.Should().Be(form);
    }

    [Fact]
    public void Constructor_Should_Throw_When_TheFormOfTheToolCallsIsNotKnown()
    {
        var act = () => new AgentOptions("m", toolCalls: (ToolCallForm)7);

        act.Should().Throw<ArgumentOutOfRangeException>().WithMessage("The form of the tool calls is not known.*");
    }

    [Fact]
    public void Constructor_Should_KeepTheLimitOfTheConversation()
    {
        var actual = new AgentOptions("m", maxConversationCharacters: 120_000);

        actual.MaxConversationCharacters.Should().Be(120_000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_Should_Throw_When_TheLimitOfTheConversationIsNotPositive(int limit)
    {
        var act = () => new AgentOptions("m", maxConversationCharacters: limit);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ForConversation_Should_LimitTheConversation_AndKeepEverythingElse_When_TheOptionsNameNoLimit()
    {
        var options = new AgentOptions("m", 7, 2, 0.3, 500, toolCalls: ToolCallForm.Text, verifyChange: true);

        var actual = options.ForConversation();

        actual.Should().BeEquivalentTo(new AgentOptions("m", 7, 2, 0.3, 500, AgentOptions.DefaultMaxConversationCharacters, ToolCallForm.Text, verifyChange: true));
    }

    [Fact]
    public void ForConversation_Should_KeepTheLimitOfTheOptions()
    {
        var options = new AgentOptions("m", maxConversationCharacters: 5_000);

        options.ForConversation().Should().BeSameAs(options);
    }

    [Fact]
    public void Constructor_Should_Throw_When_ModelIsBlank()
    {
        var act = () => new AgentOptions(" ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_Should_Throw_When_MaxIterationsIsZero()
    {
        var act = () => new AgentOptions("m", maxIterations: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
