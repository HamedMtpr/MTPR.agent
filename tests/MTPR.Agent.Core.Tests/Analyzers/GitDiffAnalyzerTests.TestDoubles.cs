using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.Analyzers;

public sealed partial class GitDiffAnalyzerTests
{
    private sealed class FakeCommandRunner(string output) : ICommandRunner
    {
        public string LastCommand { get; private set; } = string.Empty;

        public Task<CommandResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            LastCommand = $"{executable} {string.Join(" ", arguments)}";
            return Task.FromResult(new CommandResult(0, output));
        }
    }

    private sealed class FailingCommandRunner : ICommandRunner
    {
        public Task<CommandResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new CommandResult(1, "Git command failed"));
        }
    }
}
