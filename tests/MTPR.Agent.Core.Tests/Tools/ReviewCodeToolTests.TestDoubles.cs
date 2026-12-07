using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed partial class ReviewCodeToolTests
{
    private sealed class FakeReviewer : ICodeReviewer
    {
        private readonly List<ReviewIssue> issues;

        public FakeReviewer(List<ReviewIssue>? issues = null)
        {
            this.issues = issues ?? [];
        }

        public Task<ReviewReport> ReviewAsync(
            CodingSession session,
            string workspaceRoot,
            CancellationToken cancellationToken)
        {
            var summary = issues.Count == 0
                ? "No issues found. The changes look good."
                : $"Found {issues.Count} issue(s).";

            return Task.FromResult(new ReviewReport(issues, summary));
        }
    }
}
