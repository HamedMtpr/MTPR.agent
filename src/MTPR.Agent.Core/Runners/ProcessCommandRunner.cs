using System.Diagnostics;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Runs commands as child processes and kills them when cancelled or when they exceed the timeout.
/// </summary>
/// <param name="timeout">The longest time a command may run.</param>
public sealed class ProcessCommandRunner(TimeSpan timeout) : ICommandRunner
{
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
        ["CORECLR_ENABLE_NOTIFICATION_PROFILERS"] = "0"
    };

    /// <summary>
    /// Gets the default timeout of a command.
    /// </summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Creates a runner that uses <see cref="DefaultTimeout" />.
    /// </summary>
    public ProcessCommandRunner()
        : this(DefaultTimeout)
    {
    }

    /// <inheritdoc />
    public async Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var variable in environmentVariables)
        {
            startInfo.Environment[variable.Key] = variable.Value;
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        using var process = Process.Start(startInfo)!;
        using var registration = timeoutSource.Token.Register(() => process.Kill(entireProcessTree: true));

        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
            var error = process.StandardError.ReadToEndAsync(timeoutSource.Token);
            await process.WaitForExitAsync(timeoutSource.Token);

            return new(process.ExitCode, await output + await error);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(-1, $"The command '{fileName}' was stopped after exceeding the timeout of {timeout}.");
        }
    }
}
