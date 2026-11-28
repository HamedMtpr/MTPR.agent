using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Abstractions;

/// <summary>
/// Starts external processes without going through a shell.
/// </summary>
public interface ICommandRunner
{
    /// <summary>
    /// Runs an executable and waits for it to exit.
    /// </summary>
    /// <param name="fileName">The executable to start.</param>
    /// <param name="arguments">The arguments passed as separate values.</param>
    /// <param name="workingDirectory">The directory the process starts in.</param>
    /// <param name="cancellationToken">Cancels the run and kills the process.</param>
    /// <returns>The exit code and combined output.</returns>
    Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken);
}
