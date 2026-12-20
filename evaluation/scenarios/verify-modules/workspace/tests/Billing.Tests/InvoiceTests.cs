using Xunit;

namespace Billing.Tests;

public class InvoiceTests
{
    [Fact]
    public void Total_Should_AddTheTaxToTheLines() =>
        Assert.Equal(36.00m, Invoice.Total([10.00m, 20.00m], 0.2m));

    [Fact]
    public void Total_Should_RoundToCents() =>
        Assert.Equal(1.21m, Invoice.Total([1.005m], 0.2m));

    [Fact]
    public void Total_Should_BeZero_ForAnInvoiceWithoutLines() =>
        Assert.Equal(0m, Invoice.Total([], 0.2m));
}
