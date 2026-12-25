using Xunit;

namespace Shipping.Tests;

public class ShippingCalculatorTests
{
    [Fact]
    public void Charge_Should_BeTheBaseFee_ForTheFirstKilogram() =>
        Assert.Equal(4.50m, ShippingCalculator.Charge(1m, Zone.Local));

    [Fact]
    public void Charge_Should_CountAStartedKilogramAsAWholeOne() =>
        Assert.Equal(10.75m, ShippingCalculator.Charge(2.5m, Zone.National));
}
