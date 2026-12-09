using MTPR.Agent.Core.Models.Security;

namespace MTPR.Agent.Core.Options;

/// <summary>
/// What the agent may do without asking, what it has to ask for, and what it may not do.
/// </summary>
public sealed class PermissionOptions
{
    /// <summary>
    /// Gets what happens to a tool call that no rule decides.
    /// </summary>
    public PermissionMode Mode { get; }

    /// <summary>
    /// Gets the rules. Of the rules that describe a call the most restrictive one decides.
    /// </summary>
    public IReadOnlyList<PermissionRule> Rules { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="mode">What happens to a tool call that no rule decides.</param>
    /// <param name="rules">The rules. Of the rules that describe a call the most restrictive one decides.</param>
    public PermissionOptions(PermissionMode mode = PermissionMode.Default, IEnumerable<PermissionRule>? rules = null)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "The permission mode is not known.");
        }

        Mode = mode;
        Rules = [.. rules ?? []];

        if (Rules.Contains(null!))
        {
            throw new ArgumentException("A rule is missing.", nameof(rules));
        }
    }
}
