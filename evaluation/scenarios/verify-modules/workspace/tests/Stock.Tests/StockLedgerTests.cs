using Xunit;

namespace Stock.Tests;

public class StockLedgerTests
{
    [Fact]
    public void Receive_Should_AddToTheQuantity()
    {
        var ledger = new StockLedger();

        ledger.Receive("bolt", 10);
        ledger.Receive("bolt", 5);

        Assert.Equal(15, ledger.QuantityOf("bolt"));
    }

    [Fact]
    public void Ship_Should_RefuseMoreThanIsInStock()
    {
        var ledger = new StockLedger();

        ledger.Receive("nut", 3);

        Assert.Throws<InvalidOperationException>(() => ledger.Ship("nut", 4));
    }

    [Fact]
    public void Ship_Should_LeaveTheRest()
    {
        var ledger = new StockLedger();

        ledger.Receive("washer", 10);
        ledger.Ship("washer", 4);

        Assert.Equal(5, ledger.QuantityOf("washer"));
    }
}
