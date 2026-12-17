namespace MTPR.Agent.Cli.CommandLine;

/// <summary>
/// The command or its options cannot be understood.
/// </summary>
/// <param name="message">What is wrong with them.</param>
internal sealed class UsageException(string message) : Exception(message);
