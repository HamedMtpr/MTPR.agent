using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Monitoring;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Reports every external command of a runner with its program, its arguments, its exit code and its duration,
/// also a command that could not be started or that was cancelled. A command starts only while the audit log has every entry of the runner.
/// </summary>
internal sealed class MonitoredCommandRunner(ICommandRunner inner, RunMonitor monitor) : ICommandRunner
{
    /// <inheritdoc />
    /// <exception cref="IOException">The audit log lacks an entry of the runner, or does not take the one of this command.</exception>
    public async Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        monitor.EnsureAudited();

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
