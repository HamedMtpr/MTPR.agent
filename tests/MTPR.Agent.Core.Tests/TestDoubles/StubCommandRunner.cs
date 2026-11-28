using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubCommandRunner(int exitCode = 0, string output = "") : ICommandRunner
{
    public string? FileName { get; private set; }

    public IReadOnlyList<string> Arguments { get; private set; } = [];

    public int RunCount { get; private set; }

    public Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        RunCount++;
        FileName = fileName;
        Arguments = arguments;

        return Task.FromResult(new CommandResult(exitCode, output));
    }
}
