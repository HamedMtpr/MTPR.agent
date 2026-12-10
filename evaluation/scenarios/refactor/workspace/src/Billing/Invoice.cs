namespace Billing;

/// <summary>
/// An invoice for a customer in a country.
/// </summary>
/// <param name="country">The country of the customer, as a code of two letters.</param>
public sealed class Invoice(string country)
{
    private readonly List<decimal> lines = [];

    /// <summary>
    /// Gets the country of the customer, as a code of two letters.
    /// </summary>
    public string Country { get; } = country;

    /// <summary>
    /// Gets the sum of the lines without tax.
    /// </summary>
    public decimal Net => lines.Sum();

    /// <summary>
    /// Adds a line with its net amount.
    /// </summary>
    public void Add(decimal netAmount) => lines.Add(netAmount);

    /// <summary>
    /// Returns the amount to pay: the net amount plus the value added tax of the country.
    /// </summary>
    public decimal Total()
    {
        decimal rate;

        switch (Country)
        {
            case "DE":
                rate = 0.19m;
                break;
            case "FR":
                rate = 0.20m;
                break;
            case "CH":
                rate = 0.081m;
                break;
            default:
                throw new InvalidOperationException($"No tax rate is known for the country '{Country}'.");
        }

        return Math.Round(Net + Net * rate, 2, MidpointRounding.AwayFromZero);
    }
}
