using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class SequenceCommandRunner(params CommandResult[] results) : ICommandRunner
{
    private readonly Queue<CommandResult> queue = new(results);

    public Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken) =>
        Task.FromResult(queue.Dequeue());
}
