using Xunit;

namespace Loyalty.Tests;

public class PointsAcceptanceTests
{
    [Theory]
    [InlineData(100, "basic", 10)]
    [InlineData(100, "silver", 12)]
    [InlineData(100, "gold", 15)]
    [InlineData(95, "basic", 9)]
    [InlineData(99, "gold", 13)]
    [InlineData(250, "gold", 37)]
    [InlineData(20, "basic", 2)]
    public void PointsFor_Should_FollowTheRulesOfTheProgram(int amount, string tier, int expected) =>
        Assert.Equal(expected, PointsCalculator.PointsFor(amount, tier));

    [Fact]
    public void PointsFor_Should_GiveNothing_BelowTwentyUnits() =>
        Assert.Equal(0, PointsCalculator.PointsFor(19.99m, "gold"));

    [Fact]
    public void PointsFor_Should_RefuseATierThatIsNotKnown() =>
        Assert.Throws<ArgumentException>(() => PointsCalculator.PointsFor(100m, "platinum"));
}
