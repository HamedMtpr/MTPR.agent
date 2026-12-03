using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed partial class CodeReviewerTests
{
    private sealed class StubGitAnalyzer : IGitAnalyzer
    {
        public Task<GitInfo> AnalyzeAsync(string root, CancellationToken cancellationToken)
        {
            return Task.FromResult(GitInfo.NotRepository);
        }
    }

    private sealed class StubGitDiffAnalyzer : IGitDiffAnalyzer
    {
        public Task<IReadOnlyList<FileDiff>> AnalyzeDiffAsync(
            string workspaceRoot,
            string? targetBranch,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<FileDiff>>([]);
        }
    }

    private sealed class StubCodeQualityAnalyzer : ICodeQualityAnalyzer
    {
        public Task<IReadOnlyList<CodeQualityIssue>> AnalyzeAsync(
            string workspaceRoot,
            IReadOnlyList<string> filePaths,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<CodeQualityIssue>>([]);
        }
    }

    private sealed class StubCoverageAnalyzer : ICoverageAnalyzer
    {
        public Task<CoverageInfo?> AnalyzeAsync(string reportPath, CancellationToken cancellationToken)
        {
            return Task.FromResult<CoverageInfo?>(null);
        }
    }
}
