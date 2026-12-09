using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Options;

public sealed class ResourceLimitOptionsTests : UnitTest
{
    [Fact]
    public void None_Should_HaveNoLimit()
    {
        var actual = ResourceLimitOptions.None;

        actual.MaxDuration.Should().BeNull();
        actual.MaxTotalTokens.Should().BeNull();
        actual.MaxCost.Should().BeNull();
        actual.MaxModelCalls.Should().BeNull();
        actual.MaxToolCalls.Should().BeNull();
        actual.MaxToolOutputCharacters.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_KeepTheGivenLimits()
    {
        var actual = new ResourceLimitOptions(TimeSpan.FromMinutes(30), 2_000_000, 4.5m, 100, 300, 50_000);

        actual.MaxDuration.Should().Be(TimeSpan.FromMinutes(30));
        actual.MaxTotalTokens.Should().Be(2_000_000);
        actual.MaxCost.Should().Be(4.5m);
        actual.MaxModelCalls.Should().Be(100);
        actual.MaxToolCalls.Should().Be(300);
        actual.MaxToolOutputCharacters.Should().Be(50_000);
    }

    [Fact]
    public void Constructor_Should_Throw_When_ALimitIsNotPositive()
    {
        var duration = () => new ResourceLimitOptions(maxDuration: TimeSpan.Zero);
        var tokens = () => new ResourceLimitOptions(maxTotalTokens: 0);
        var cost = () => new ResourceLimitOptions(maxCost: -0.01m);
        var modelCalls = () => new ResourceLimitOptions(maxModelCalls: 0);
        var toolCalls = () => new ResourceLimitOptions(maxToolCalls: -1);
        var output = () => new ResourceLimitOptions(maxToolOutputCharacters: 0);

        duration.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxDuration");
        tokens.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxTotalTokens");
        cost.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxCost");
        modelCalls.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxModelCalls");
        toolCalls.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxToolCalls");
        output.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxToolOutputCharacters");
    }
}
