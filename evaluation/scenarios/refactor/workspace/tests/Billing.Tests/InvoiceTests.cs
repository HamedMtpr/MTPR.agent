using Xunit;

namespace Billing.Tests;

public class InvoiceTests
{
    [Fact]
    public void Total_Should_AddTheTaxOfGermany() => Assert.Equal(119.00m, invoiceOf("DE", 60m, 40m).Total());

    [Fact]
    public void Total_Should_AddTheTaxOfFrance() => Assert.Equal(12.00m, invoiceOf("FR", 10m).Total());

    [Fact]
    public void Total_Should_Fail_ForACountryWithoutARate() =>
        Assert.Throws<InvalidOperationException>(() => invoiceOf("XX", 10m).Total());

    private static Invoice invoiceOf(string country, params decimal[] lines)
    {
        Invoice invoice = new(country);

        foreach (var line in lines)
        {
            invoice.Add(line);
        }

        return invoice;
    }
}
