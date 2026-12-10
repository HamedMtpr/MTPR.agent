namespace Loyalty;

/// <summary>
/// The tiers of the members of the loyalty program.
/// </summary>
public static class MemberTiers
{
    /// <summary>The tier of every new member.</summary>
    public const string Basic = "basic";

    /// <summary>The second tier.</summary>
    public const string Silver = "silver";

    /// <summary>The highest tier.</summary>
    public const string Gold = "gold";

    /// <summary>
    /// Gets the tiers, the lowest first.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = [Basic, Silver, Gold];
}
