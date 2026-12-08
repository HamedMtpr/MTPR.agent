using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Answers every command with the result that a test computes from its arguments, and remembers the commands.
/// </summary>
public sealed class ScriptedCommandRunner(Func<IReadOnlyList<string>, CommandResult> answer) : ICommandRunner
{
    public List<string> Commands { get; } = [];

    public Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Commands.Add($"{fileName} {string.Join(' ', arguments)}");

        return Task.FromResult(answer(arguments));
    }
}
