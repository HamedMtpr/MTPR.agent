using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageEvidenceTests : UnitTest
{
    [Theory]
    [InlineData("diff --git a/simple.cs b/simple.cs", "simple.cs")]
    [InlineData("diff --git \"a/file\\twith\\ttabs.cs\" \"b/file\\twith\\ttabs.cs\"", "file\twith\ttabs.cs")]
    [InlineData("diff --git \"a/file\\nwith\\nnewlines.cs\" \"b/file\\nwith\\nnewlines.cs\"", "file\nwith\nnewlines.cs")]
    [InlineData("diff --git \"a/file\\rwith\\rcarriage.cs\" \"b/file\\rwith\\rcarriage.cs\"", "file\rwith\rcarriage.cs")]
    [InlineData("diff --git \"a/file\\\"with\\\"quotes.cs\" \"b/file\\\"with\\\"quotes.cs\"", "file\"with\"quotes.cs")]
    [InlineData("diff --git \"a/file\\\\with\\\\backslash.cs\" \"b/file\\\\with\\\\backslash.cs\"", "file\\with\\backslash.cs")]
    [InlineData("diff --git \"a/src/\\330\\252\\330\\263\\330\\252.cs\" \"b/src/\\330\\252\\330\\263\\330\\252.cs\"", "src/تست.cs")]
    public void ExtractChangedFiles_DecodesEscapeSequences(string diffHeader, string expectedPath)
    {
        var gitDiff = $@"{diffHeader}
index 1234567..abcdefg 100644
--- a/{expectedPath}
+++ b/{expectedPath}
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be(expectedPath);
    }
}
