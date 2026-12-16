namespace Loyalty;

/// <summary>
/// Calculates the loyalty points that an order earns.
/// </summary>
public static class PointsCalculator
{
    /// <summary>
    /// Returns the points that an order earns.
    /// </summary>
    /// <param name="orderAmount">The amount of the order.</param>
    /// <param name="tier">The tier of the member, one of <see cref="MemberTiers"/>.</param>
    public static int PointsFor(decimal orderAmount, string tier) =>
        throw new NotImplementedException("The rules of the loyalty program are not implemented yet.");
}
