using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_ApplyDefaults()
    {
        var actual = new EngineeringOptions(Path.Combine("state", "tasks"));

        actual.CheckpointDirectory.Should().Be(Path.GetFullPath(Path.Combine("state", "tasks")));
        actual.RunBaselineTests.Should().BeTrue();
        actual.RequirePullRequest.Should().BeFalse();
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void Constructor_Should_KeepTheGivenSettings()
    {
        var time = new FixedTimeProvider(EngineeringTestData.Started);

        var actual = new EngineeringOptions("tasks", runBaselineTests: false, requirePullRequest: true, timeProvider: time);

        actual.RunBaselineTests.Should().BeFalse();
        actual.RequirePullRequest.Should().BeTrue();
        actual.TimeProvider.Should().BeSameAs(time);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_CheckpointDirectoryIsBlank(string directory)
    {
        var act = () => new EngineeringOptions(directory);

        act.Should().Throw<ArgumentException>();
    }
}
