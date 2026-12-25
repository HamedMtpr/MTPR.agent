namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// A way in which the agent asks for the approval of the user, or does without it.
/// </summary>
/// <param name="Name">The name of the permission mode, as the settings write it.</param>
/// <param name="Title">The name of the choice, in a word or two.</param>
/// <param name="Description">What the agent does without asking, and what it asks before.</param>
public sealed record PermissionChoice(string Name, string Title, string Description)
{
    /// <summary>
    /// The permission mode of settings that name none.
    /// </summary>
    internal const string Default = "default";

    /// <summary>
    /// The two choices that every session has.
    /// </summary>
    private static readonly PermissionChoice[] always =
    [
        new(Default, "Manual", "The agent asks before every change of a file and before every command, builds and tests included."),
        new(
            "automatic",
            "Automatic",
            "The agent changes files, builds and runs tests without asking. It asks before what is risky: a file that is deleted or moved, "
            + "the version of a package, a change of the Git repository, and any other command."),
    ];

    /// <summary>
    /// The modes that only the settings choose, because few users need them.
    /// </summary>
    private static readonly PermissionChoice[] others =
    [
        new("acceptEdits", "Accept edits", "The agent changes files without asking. It asks before every command, builds and tests included."),
        new("readOnly", "Read only", "The agent reads the code and changes nothing."),
        new("autonomous", "Autonomous", "The agent never asks, whatever it does."),
    ];

    /// <summary>
    /// Gets the choices of a session: the manual and the automatic one, and the ones that its settings name.
    /// </summary>
    /// <param name="named">The permission modes that the settings name.</param>
    /// <returns>The choices.</returns>
    internal static IReadOnlyList<PermissionChoice> For(params IEnumerable<string> named) =>
        [.. always, .. named.Distinct().Where(name => always.All(choice => choice.Name != name)).Select(describe)];

    private static PermissionChoice describe(string name) =>
        others.FirstOrDefault(choice => choice.Name == name) ?? new(name, Wording.Words(name), "The settings choose this mode.");
}
