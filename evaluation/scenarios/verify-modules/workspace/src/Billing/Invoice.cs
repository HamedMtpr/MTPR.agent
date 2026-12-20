namespace Billing;

/// <summary>
/// Totals the lines of an invoice.
/// </summary>
public static class Invoice
{
    /// <summary>
    /// Returns the total of the lines with the tax, rounded to cents.
    /// </summary>
    /// <param name="lines">The net amounts of the lines.</param>
    /// <param name="taxRate">The tax rate, such as 0.2 for 20 %.</param>
    public static decimal Total(IEnumerable<decimal> lines, decimal taxRate)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentOutOfRangeException.ThrowIfNegative(taxRate);

        var net = lines.Sum();

        return Math.Round(net * (1 + taxRate), 2, MidpointRounding.AwayFromZero);
    }
}
