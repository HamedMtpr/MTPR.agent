using System.IO.Enumeration;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Options;

/// <summary>
/// The conditions that every command of the agent starts under: which programs may run, where they start,
/// which environment variables they see, how long they may run and how much output is kept.
/// </summary>
public sealed class SandboxOptions
{
    /// <summary>
    /// Default upper bound on the characters that are kept of the output of one command, for each of its two output streams.
    /// </summary>
    public const int DefaultMaxOutputCharacters = 400_000;

    private static readonly TimeSpan maxTimeout = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    /// <summary>
    /// Gets the programs that may run by default.
    /// </summary>
    public static IReadOnlyList<string> DefaultAllowedExecutables { get; } = ["dotnet", "git"];

    /// <summary>
    /// Gets the environment variables that a command inherits by default: what the operating system, the .NET SDK,
    /// NuGet, MSBuild and Git need to work. A name can end with <c>*</c> to stand for every name with that beginning.
    /// </summary>
    public static IReadOnlyList<string> DefaultInheritedVariables { get; } =
    [
        "PATH", "PATHEXT", "SystemRoot", "SystemDrive", "windir", "ComSpec", "OS",
        "TEMP", "TMP", "TMPDIR",
        "HOME", "USER", "LOGNAME", "SHELL", "USERPROFILE", "HOMEDRIVE", "HOMEPATH", "USERNAME", "USERDOMAIN", "COMPUTERNAME",
        "APPDATA", "LOCALAPPDATA", "ProgramData", "ALLUSERSPROFILE", "PUBLIC",
        "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432", "CommonProgramFiles", "CommonProgramFiles(x86)", "CommonProgramW6432",
        "NUMBER_OF_PROCESSORS", "PROCESSOR_*",
        "LANG", "LANGUAGE", "LC_*", "TZ", "TERM", "XDG_*", "SSL_CERT_FILE", "SSL_CERT_DIR",
        "DOTNET_*", "NUGET_*", "MSBUILD*"
    ];

    /// <summary>
    /// Gets the absolute workspace root. A command starts in it or below it.
    /// </summary>
    public string WorkspaceRoot { get; }

    /// <summary>
    /// Gets the programs that may run, as they are named when they are started.
    /// </summary>
    public IReadOnlyList<string> AllowedExecutables { get; }

    /// <summary>
    /// Gets the environment variables of the agent that a command inherits. A name can end with <c>*</c>.
    /// </summary>
    public IReadOnlyList<string> InheritedVariables { get; }

    /// <summary>
    /// Gets the environment variables that every command gets with a fixed value.
    /// </summary>
    public IReadOnlyDictionary<string, string> Variables { get; }

    /// <summary>
    /// Gets the longest time a command may run.
    /// </summary>
    public TimeSpan Timeout { get; }

    /// <summary>
    /// Gets the upper bound on the characters that are kept of each of the two output streams of a command.
    /// </summary>
    public int MaxOutputCharacters { get; }

    /// <summary>
    /// Gets the program that starts every command inside an isolation of the operating system, or <see langword="null"/> when commands are started directly.
    /// </summary>
    public SandboxLauncher? Launcher { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root. A command starts in it or below it.</param>
    /// <param name="allowedExecutables">The programs that may run; <see cref="DefaultAllowedExecutables"/> when omitted.</param>
    /// <param name="inheritedVariables">The environment variables that a command inherits; <see cref="DefaultInheritedVariables"/> when omitted.</param>
    /// <param name="variables">Environment variables that every command gets with a fixed value.</param>
    /// <param name="timeout">The longest time a command may run; five minutes when omitted.</param>
    /// <param name="maxOutputCharacters">Upper bound on the characters that are kept of each output stream of a command.</param>
    /// <param name="launcher">A program that starts every command inside an isolation of the operating system.</param>
    public SandboxOptions(
        string workspaceRoot,
        IEnumerable<string>? allowedExecutables = null,
        IEnumerable<string>? inheritedVariables = null,
        IReadOnlyDictionary<string, string>? variables = null,
        TimeSpan? timeout = null,
        int maxOutputCharacters = DefaultMaxOutputCharacters,
        SandboxLauncher? launcher = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxOutputCharacters, 1);

        var limit = timeout ?? TimeSpan.FromMinutes(5);

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit, TimeSpan.Zero, nameof(timeout));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, maxTimeout, nameof(timeout));

        WorkspaceRoot = Path.GetFullPath(workspaceRoot);
        AllowedExecutables = [.. (allowedExecutables ?? DefaultAllowedExecutables).Select(notBlank)];
        InheritedVariables = [.. (inheritedVariables ?? DefaultInheritedVariables).Select(notBlank)];
        Variables = variables ?? new Dictionary<string, string>();
        Timeout = limit;
        MaxOutputCharacters = maxOutputCharacters;
        Launcher = launcher;
    }

    /// <summary>
    /// Determines whether a program may run.
    /// </summary>
    /// <param name="fileName">The program as it is named when it is started.</param>
    /// <returns><see langword="true"/> when the program is on the list.</returns>
    public bool AllowsExecutable(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        return AllowedExecutables.Contains(fileName, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Determines whether a command may start in a directory.
    /// </summary>
    /// <param name="directory">The directory that the command starts in.</param>
    /// <returns><see langword="true"/> when the directory is the workspace root or lies below it.</returns>
    public bool AllowsDirectory(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        return RepositoryPath.IsInside(WorkspaceRoot, directory);
    }

    /// <summary>
    /// Determines whether a command inherits an environment variable of the agent.
    /// </summary>
    /// <param name="name">The name of the variable.</param>
    /// <returns><see langword="true"/> when the name is on the list.</returns>
    public bool Inherits(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return InheritedVariables.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true));
    }

    private static string notBlank(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        return value;
    }
}
