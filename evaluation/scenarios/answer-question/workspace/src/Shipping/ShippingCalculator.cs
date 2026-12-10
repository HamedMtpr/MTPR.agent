namespace Shipping;

/// <summary>
/// Calculates what the shipping of a parcel costs.
/// </summary>
public static class ShippingCalculator
{
    private const decimal perAdditionalKilogram = 1.75m;
    private const decimal remoteSurcharge = 0.15m;

    /// <summary>
    /// Returns the charge for a parcel.
    /// </summary>
    /// <param name="weightInKilograms">The weight of the parcel.</param>
    /// <param name="zone">The zone of the destination.</param>
    public static decimal Charge(decimal weightInKilograms, Zone zone)
    {
        // The first kilogram is part of the base fee. Every further kilogram costs extra, and a started kilogram counts as a whole one.
        var additionalKilograms = Math.Max(0, (int)Math.Ceiling(weightInKilograms) - 1);
        var charge = ZoneFees.BaseFeeOf(zone) + additionalKilograms * perAdditionalKilogram;

        if (zone == Zone.Remote)
        {
            charge += charge * remoteSurcharge;
        }

        return Math.Round(charge, 2, MidpointRounding.AwayFromZero);
    }
}
