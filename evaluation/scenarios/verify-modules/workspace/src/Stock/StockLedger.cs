namespace Stock;

/// <summary>
/// Keeps the quantity of every item in stock.
/// </summary>
public sealed class StockLedger
{
    private readonly Dictionary<string, int> quantities = new(StringComparer.Ordinal);

    /// <summary>
    /// Returns the quantity of an item in stock.
    /// </summary>
    public int QuantityOf(string item) => quantities.GetValueOrDefault(item);

    /// <summary>
    /// Adds a delivery to the stock.
    /// </summary>
    public void Receive(string item, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        quantities[item] = QuantityOf(item) + quantity;
    }

    /// <summary>
    /// Takes a shipment from the stock. A shipment of more than is in stock is refused.
    /// </summary>
    public void Ship(string item, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        var available = QuantityOf(item);

        if (quantity > available)
        {
            throw new InvalidOperationException($"Only {available} of '{item}' are in stock.");
        }

        quantities[item] = available - quantity;
    }
}
