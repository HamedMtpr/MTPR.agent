namespace Shipping;

/// <summary>
/// The fees of the zones.
/// </summary>
public static class ZoneFees
{
    /// <summary>
    /// Returns the base fee of a zone, which includes the first kilogram of a parcel.
    /// </summary>
    public static decimal BaseFeeOf(Zone zone) =>
        zone switch
        {
            Zone.Local => 4.50m,
            Zone.National => 7.25m,
            Zone.Remote => 12.00m,
            _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "The zone is not known."),
        };
}
