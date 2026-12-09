namespace MTPR.Agent.Core.Models.Security;

/// <summary>
/// Decides the tool calls that it describes: the calls of a tool, or the calls with a kind of access,
/// and among them the calls whose subject matches a pattern.
/// </summary>
public sealed record PermissionRule
{
    private PermissionRule(string? tool, ToolAccess? access, string? pattern, PermissionDecision decision)
    {
        if (pattern is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        }

        Tool = tool;
        Access = access;
        Pattern = pattern;
        Decision = decision;
    }

    /// <summary>
    /// Gets the pattern for the names of the tools that the rule is for, or <see langword="null"/> when the rule is for a kind of access.
    /// </summary>
    public string? Tool { get; }

    /// <summary>
    /// Gets the kind of access that the rule is for, or <see langword="null"/> when the rule is for tools.
    /// </summary>
    public ToolAccess? Access { get; }

    /// <summary>
    /// Gets the pattern for the subject of a call: the path that a file tool names, the command line of a command,
    /// or the operation of the Git tool. <see langword="null"/> stands for every call.
    /// </summary>
    public string? Pattern { get; }

    /// <summary>
    /// Gets what the rule says about the calls that it describes.
    /// </summary>
    public PermissionDecision Decision { get; }

    /// <summary>
    /// Creates a rule for the calls of tools.
    /// </summary>
    /// <param name="tool">The name of the tool, in which <c>*</c> stands for any characters.</param>
    /// <param name="decision">What the rule says about the calls.</param>
    /// <param name="pattern">The pattern for the subject of a call, or <see langword="null"/> for every call of the tools.</param>
    /// <returns>The rule.</returns>
    public static PermissionRule ForTool(string tool, PermissionDecision decision, string? pattern = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tool);

        return new(tool, null, pattern, decision);
    }

    /// <summary>
    /// Creates a rule for the calls with a kind of access, whichever tool makes them.
    /// </summary>
    /// <param name="access">The kind of access.</param>
    /// <param name="decision">What the rule says about the calls.</param>
    /// <param name="pattern">The pattern for the subject of a call, or <see langword="null"/> for every call with the access.</param>
    /// <returns>The rule.</returns>
    public static PermissionRule ForAccess(ToolAccess access, PermissionDecision decision, string? pattern = null) =>
        new(null, access, pattern, decision);

    /// <summary>
    /// Describes the rule in a few words for messages and for the audit log.
    /// </summary>
    /// <returns>The decision, what the rule is for, and its pattern.</returns>
    public string Describe()
    {
        var decision = Decision.ToString().ToLowerInvariant();
        var target = Tool is null ? $"{Access!.Value.ToString().ToLowerInvariant()} access" : $"the tool '{Tool}'";

        return Pattern is null ? $"{decision} {target}" : $"{decision} {target} on '{Pattern}'";
    }
}
