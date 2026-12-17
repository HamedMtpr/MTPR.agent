namespace MTPR.Agent.Cli.CommandLine;

/// <summary>
/// A command cannot be done: the service cannot be found, or what the command names does not exist.
/// </summary>
/// <param name="message">What went wrong, in words for the user.</param>
internal sealed class CommandException(string message) : Exception(message);
