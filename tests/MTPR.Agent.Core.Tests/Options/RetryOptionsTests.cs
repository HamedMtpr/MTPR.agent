using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Options;

public sealed class RetryOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_UseTheDefaults_When_NothingIsGiven()
    {
        var actual = new RetryOptions();

        actual.MaxAttempts.Should().Be(4);
        actual.InitialDelay.Should().Be(TimeSpan.FromSeconds(1));
        actual.MaxDelay.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void None_Should_TryACallOnce()
    {
        RetryOptions.None.MaxAttempts.Should().Be(1);
    }

    [Fact]
    public void Constructor_Should_Throw_When_AValueIsNotUsable()
    {
        var noAttempt = () => new RetryOptions(maxAttempts: 0);
        var negativeDelay = () => new RetryOptions(initialDelay: TimeSpan.FromSeconds(-1));
        var shortMaximum = () => new RetryOptions(initialDelay: TimeSpan.FromSeconds(5), maxDelay: TimeSpan.FromSeconds(4));

        noAttempt.Should().Throw<ArgumentOutOfRangeException>();
        negativeDelay.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("initialDelay");
        shortMaximum.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxDelay");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    [InlineData(5, 16)]
    [InlineData(6, 30)]
    [InlineData(40, 30)]
    [InlineData(1_000, 30)]
    public void DelayAfter_Should_DoubleTheWaitUpToTheLongestOne(int attempt, int expectedSeconds)
    {
        new RetryOptions().DelayAfter(attempt).Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void DelayAfter_Should_NotWait_When_NoWaitIsConfigured()
    {
        var options = new RetryOptions(initialDelay: TimeSpan.Zero, maxDelay: TimeSpan.Zero);

        options.DelayAfter(1).Should().Be(TimeSpan.Zero);
        options.DelayAfter(3).Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void DelayAfter_Should_Throw_When_TheAttemptIsNotPositive()
    {
        var act = () => new RetryOptions().DelayAfter(0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
