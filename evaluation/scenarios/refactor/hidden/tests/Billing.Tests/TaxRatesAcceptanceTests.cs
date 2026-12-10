using Xunit;

namespace Billing.Tests;

public class TaxRatesAcceptanceTests
{
    [Theory]
    [InlineData("DE", 0.19)]
    [InlineData("FR", 0.20)]
    [InlineData("CH", 0.081)]
    public void RateOf_Should_ReturnTheRateOfTheCountry(string country, double expected) =>
        Assert.Equal((decimal)expected, TaxRates.RateOf(country));

    [Fact]
    public void RateOf_Should_Fail_ForACountryWithoutARate() =>
        Assert.Throws<InvalidOperationException>(() => TaxRates.RateOf("XX"));

    [Fact]
    public void Total_Should_StillAddTheTaxOfSwitzerland()
    {
        Invoice invoice = new("CH");

        invoice.Add(100m);

        Assert.Equal(108.10m, invoice.Total());
    }
}
