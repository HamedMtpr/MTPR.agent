using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Evaluation.Tests.TestDoubles;

/// <summary>
/// A command runner that starts nothing: it records every command and answers it as the test says.
/// </summary>
/// <param name="respond">Answers a command.</param>
internal sealed class ScriptedCommandRunner(Func<ScriptedCommandRunner.Command, CommandResult> respond) : ICommandRunner
{
    /// <summary>
    /// Gets the commands in the order in which they were run.
    /// </summary>
    public List<Command> Commands { get; } = [];

    public Task<CommandResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        Command command = new(fileName, arguments, workingDirectory);

        Commands.Add(command);

        return Task.FromResult(respond(command));
    }

    /// <summary>
    /// One command that was run.
    /// </summary>
    internal sealed record Command(string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory)
    {
        /// <summary>
        /// Gets the command as it is written on a command line.
        /// </summary>
        public string Line => $"{FileName} {string.Join(' ', Arguments)}";

        /// <returns>The value of an option of the command.</returns>
        public string ValueOf(string option) => Arguments[Arguments.ToList().IndexOf(option) + 1];
    }
}
