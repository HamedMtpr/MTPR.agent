namespace MTPR.Agent.Core.Models;

/// <summary>
/// The outcome of an external process.
/// </summary>
/// <param name="ExitCode">The process exit code.</param>
/// <param name="Output">Standard output followed by standard error.</param>
public sealed record CommandResult(int ExitCode, string Output);
