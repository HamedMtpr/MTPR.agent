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
}
