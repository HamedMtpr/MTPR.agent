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
