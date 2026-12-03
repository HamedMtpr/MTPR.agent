using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed partial class CodeReviewerTests
{
    private sealed class StubGitAnalyzer : IGitAnalyzer
    {
        public Task<GitInfo> AnalyzeAsync(string root, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GitInfo(false, string.Empty, string.Empty));
        }

        public Task<GitStatus> GetStatusAsync(string root, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GitStatus(0, 0, 0));
        }
    }

    private sealed class StubCodeAnalyzer : ICodeAnalyzer
    {
        public Task<CodeInfo> AnalyzeAsync(
            string root,
            IReadOnlyList<string> sourceFiles,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new CodeInfo([], [], []));
        }
    }
}
