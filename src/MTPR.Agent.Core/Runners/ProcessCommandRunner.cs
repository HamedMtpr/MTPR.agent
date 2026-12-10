using System.Diagnostics;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Runs commands as child processes and kills them when cancelled or when they exceed the timeout.
/// A command cannot ask for input. With sandbox options only the listed programs run, they start inside the workspace,
/// they see only the listed environment variables, and their output is kept up to a limit.
/// </summary>
public sealed class ProcessCommandRunner : ICommandRunner
{
    private const int bufferCharacters = 4_096;

    // How long a process that was killed is given to end. It is gone within moments; one that is not is not waited for without an end.
    private static readonly TimeSpan endOfAStoppedProcess = TimeSpan.FromSeconds(10);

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
        ["GIT_TERMINAL_PROMPT"] = "0"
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
        catch (OperationCanceledException)
        {
            // The process was killed and is gone a moment later. Until then it holds its files and its working directory,
            // so a command counts as stopped when its process has ended, and not when the order to stop it was given.
            await Task.WhenAny(process.WaitForExitAsync(CancellationToken.None), Task.Delay(endOfAStoppedProcess, CancellationToken.None));

            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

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

        foreach (var argument in arguments)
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
