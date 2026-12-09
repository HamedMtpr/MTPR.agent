namespace MTPR.Agent.Core.Models.Security;

/// <summary>
/// A program that starts every command of the agent inside an isolation of the operating system, such as a container or a sandbox tool.
/// The command and its arguments follow the arguments of the launcher.
/// </summary>
/// <param name="FileName">The executable of the launcher.</param>
/// <param name="Arguments">
/// The arguments of the launcher. <see cref="WorkspacePlaceholder"/> is replaced by the workspace root
/// and <see cref="WorkingDirectoryPlaceholder"/> by the directory that the command starts in.
/// </param>
public sealed record SandboxLauncher(string FileName, IReadOnlyList<string> Arguments)
{
    /// <summary>
    /// The text in an argument that is replaced by the workspace root.
    /// </summary>
    public const string WorkspacePlaceholder = "{workspace}";

    /// <summary>
    /// The text in an argument that is replaced by the directory that the command starts in.
    /// </summary>
    public const string WorkingDirectoryPlaceholder = "{workingDirectory}";
}
