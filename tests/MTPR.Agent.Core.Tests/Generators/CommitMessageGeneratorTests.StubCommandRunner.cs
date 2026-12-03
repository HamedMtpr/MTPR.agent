namespace MTPR.Agent.Core.Tests.Generators;

public sealed partial class CommitMessageGeneratorTests
{
    private sealed class StubCommandRunner : MTPR.Agent.Core.Abstractions.ICommandRunner
    {
        public string Output { get; set; } = string.Empty;
        public List<string> Outputs { get; set; } = [];
        public List<int> ExitCodes { get; set; } = [];
        public List<string> Arguments { get; private set; } = [];
        public int RunCount { get; private set; }

        public Task<MTPR.Agent.Core.Models.CommandResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            Arguments = [.. arguments];
            RunCount++;

            var output = Outputs.Count > 0 && RunCount <= Outputs.Count
                ? Outputs[RunCount - 1]
                : Output;

            var exitCode = RunCount <= ExitCodes.Count ? ExitCodes[RunCount - 1] : 0;
            return Task.FromResult(new MTPR.Agent.Core.Models.CommandResult(exitCode, output));
        }
    }
}
