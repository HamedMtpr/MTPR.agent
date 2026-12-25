using Xunit;

namespace Shipping.Tests;

public class WeightLimitAcceptanceTests
{
    [Theory]
    [InlineData(20, Zone.Local, 37.75)]
    [InlineData(20, Zone.National, 40.50)]
    [InlineData(10, Zone.Remote, 31.91)]
    public void Charge_Should_TakeTheHeaviestParcelOfAZone(double weight, Zone zone, double expected) =>
        Assert.Equal((decimal)expected, ShippingCalculator.Charge((decimal)weight, zone));

    [Theory]
    [InlineData(20.01, Zone.Local)]
    [InlineData(20.01, Zone.National)]
    [InlineData(25, Zone.National)]
    [InlineData(10.01, Zone.Remote)]
    [InlineData(20, Zone.Remote)]
    public void Charge_Should_RefuseAHeavierParcel(double weight, Zone zone)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => ShippingCalculator.Charge((decimal)weight, zone));

        Assert.Equal("weightInKilograms", exception.ParamName);
    }

    [Theory]
    [InlineData(1, Zone.Local, 4.50)]
    [InlineData(3, Zone.Remote, 17.83)]
    [InlineData(5, Zone.National, 14.25)]
    public void Charge_Should_StayAsItWas_BelowTheLimit(double weight, Zone zone, double expected) =>
        Assert.Equal((decimal)expected, ShippingCalculator.Charge((decimal)weight, zone));
}
