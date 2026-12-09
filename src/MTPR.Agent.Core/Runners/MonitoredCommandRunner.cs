using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Monitoring;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Reports every external command of a runner with its program, its arguments, its exit code and its duration,
/// also a command that could not be started or that was cancelled.
/// </summary>
internal sealed class MonitoredCommandRunner(ICommandRunner inner, RunMonitor monitor) : ICommandRunner
{
    /// <inheritdoc />
    public async Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var started = monitor.TimeProvider.GetTimestamp();
        int? exitCode = null;

        try
        {
            var result = await inner.RunAsync(fileName, arguments, workingDirectory, cancellationToken);

            exitCode = result.ExitCode;

            return result;
        }
        finally
        {
            monitor.CommandExecuted(fileName, arguments, workingDirectory, exitCode, monitor.TimeProvider.GetElapsedTime(started));
        }
    }
}
