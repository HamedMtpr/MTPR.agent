namespace Shipping;

/// <summary>
/// The zone of a destination, seen from the warehouse.
/// </summary>
public enum Zone
{
    /// <summary>The city of the warehouse.</summary>
    Local,

    /// <summary>The rest of the country.</summary>
    National,

    /// <summary>Islands and mountain regions that a carrier reaches only with extra effort.</summary>
    Remote,
}
