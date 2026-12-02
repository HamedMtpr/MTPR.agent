namespace MTPR.Agent.Core.Tests.Tools;

public sealed partial class GenerateCommitMessageToolTests
{
    private sealed class StubCommandRunner : MTPR.Agent.Core.Abstractions.ICommandRunner
    {
        public string Output { get; set; } = string.Empty;

        public Task<MTPR.Agent.Core.Models.CommandResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new MTPR.Agent.Core.Models.CommandResult(0, Output));
        }
    }
}
