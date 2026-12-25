using System.Diagnostics;
using System.Text;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Runs commands as child processes and kills them when cancelled or when they exceed the timeout.
/// A command cannot ask for input, and Git runs no hook when it only looks at the state of the workspace.
/// With sandbox options only the listed programs run, they start inside the workspace, they see only the listed environment
/// variables, and their output is kept up to a limit.
/// </summary>
public sealed class ProcessCommandRunner : ICommandRunner
{
    private const int bufferCharacters = 4_096;

    private static readonly Dictionary<string, string> environmentVariables = new()
    {
        ["MSBUILDDISABLENODEREUSE"] = "1",
        ["UseSharedCompilation"] = "false",

        // A profiler that is attached to this process is configured in the environment, which a command inherits.
        // The profiler would be loaded into every build, compiler and test process of the command and slow them all down.
        ["DOTNET_ENABLE_PROFILING"] = "0",
        ["CORECLR_ENABLE_PROFILING"] = "0",
        ["COR_ENABLE_PROFILING"] = "0",
        ["DOTNET_ENABLE_NOTIFICATION_PROFILERS"] = "0",
        ["CORECLR_ENABLE_NOTIFICATION_PROFILERS"] = "0",

        // Nobody answers a command, so Git fails instead of waiting for a user name or a password.
        ["GIT_TERMINAL_PROMPT"] = "0",

        // The output of a command is read as UTF-8. The command line of .NET writes UTF-8 by itself where the system is known
        // to support it, and is told to do so everywhere.
        ["DOTNET_CLI_FORCE_UTF8_ENCODING"] = "1"
    };

    /// <summary>
    /// Gets the default timeout of a command.
    /// </summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    private readonly TimeSpan timeout;
    private readonly SandboxOptions? sandbox;

    /// <summary>
    /// Creates a runner that uses <see cref="DefaultTimeout" />.
    /// </summary>
    public ProcessCommandRunner()
        : this(DefaultTimeout)
    {
    }

    /// <summary>
    /// Creates a runner whose commands inherit the environment of the agent and may run for the given time.
    /// </summary>
    /// <param name="timeout">The longest time a command may run.</param>
    public ProcessCommandRunner(TimeSpan timeout)
    {
        this.timeout = timeout;
    }

    /// <summary>
    /// Creates a runner that starts every command under the conditions of a sandbox.
    /// </summary>
    /// <param name="sandbox">Which programs may run, where they start, what they see and how long they may run.</param>
    public ProcessCommandRunner(SandboxOptions sandbox)
    {
        ArgumentNullException.ThrowIfNull(sandbox);

        this.sandbox = sandbox;
        timeout = sandbox.Timeout;
    }

    /// <inheritdoc />
    /// <exception cref="PolicyViolationException">The sandbox does not allow the program or the working directory.</exception>
    public async Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = createStartInfo(fileName, arguments, workingDirectory);

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        using var process = Process.Start(startInfo)!;
        using var registration = timeoutSource.Token.Register(() => process.Kill(entireProcessTree: true));

        // A command that waits for input would wait until the timeout, so it finds its input closed.
        process.StandardInput.Close();

        try
        {
            var output = readAsync(process.StandardOutput, timeoutSource.Token);
            var error = readAsync(process.StandardError, timeoutSource.Token);
            await process.WaitForExitAsync(timeoutSource.Token);

            return new(process.ExitCode, await output + await error);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(-1, $"The command '{fileName}' was stopped after exceeding the timeout of {timeout}.");
        }
    }

    private ProcessStartInfo createStartInfo(string fileName, IReadOnlyList<string> arguments, string workingDirectory)
    {
        var launcher = authorize(fileName, workingDirectory);
        var startInfo = new ProcessStartInfo(launcher?.FileName ?? fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,

            // Without a named encoding the output is read with the code page of the console that the host happens to run in.
            // On Windows that is rarely UTF-8, which is what Git and the tools of .NET write, so every character outside of ASCII
            // would reach the model as other characters.
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (sandbox is not null)
        {
            foreach (var name in startInfo.Environment.Keys.Where(name => !sandbox.Inherits(name)).ToList())
            {
                startInfo.Environment.Remove(name);
            }

            foreach (var variable in sandbox.Variables)
            {
                startInfo.Environment[variable.Key] = variable.Value;
            }
        }

        foreach (var variable in environmentVariables)
        {
            startInfo.Environment[variable.Key] = variable.Value;
        }

        if (launcher is not null)
        {
            foreach (var argument in launcher.Arguments)
            {
                startInfo.ArgumentList.Add(argument
                    .Replace(SandboxLauncher.WorkspacePlaceholder, sandbox!.WorkspaceRoot, StringComparison.Ordinal)
                    .Replace(SandboxLauncher.WorkingDirectoryPlaceholder, workingDirectory, StringComparison.Ordinal));
            }

            startInfo.ArgumentList.Add(fileName);
        }

        foreach (var argument in GitSettings.For(fileName, arguments).Concat(arguments))
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    /// <returns>The launcher that starts the command, or <see langword="null"/> when the command is started directly.</returns>
    private SandboxLauncher? authorize(string fileName, string workingDirectory)
    {
        if (sandbox is null)
        {
            return null;
        }

        if (!sandbox.AllowsExecutable(fileName))
        {
            throw new PolicyViolationException($"The sandbox does not allow the program '{fileName}'.");
        }

        if (!sandbox.AllowsDirectory(workingDirectory))
        {
            throw new PolicyViolationException($"The sandbox does not allow a command to start in '{workingDirectory}', which is outside the workspace.");
        }

        return sandbox.Launcher;
    }

    // The whole output of a command can be far larger than what anybody reads, so only a bounded part of it is kept in memory.
    private async Task<string> readAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var output = new BoundedOutput(sandbox?.MaxOutputCharacters);
        var buffer = new char[bufferCharacters];
        int read;

        while ((read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
        {
            output.Append(buffer.AsSpan(0, read));
        }

        return output.ToString();
    }
}
