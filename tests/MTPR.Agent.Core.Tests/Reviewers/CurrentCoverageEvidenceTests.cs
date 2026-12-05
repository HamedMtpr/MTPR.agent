using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageEvidenceTests : UnitTest
{
    [Fact]
    public void ExtractChangedFiles_DecodesTabEscape()
    {
        var gitDiff = @"diff --git ""a/file\twith\ttabs.cs"" ""b/file\twith\ttabs.cs""
index 1234567..abcdefg 100644
--- ""a/file\twith\ttabs.cs""
+++ ""b/file\twith\ttabs.cs""
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be("file\twith\ttabs.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesNewlineEscape()
    {
        var gitDiff = @"diff --git ""a/file\nwith\nnewlines.cs"" ""b/file\nwith\nnewlines.cs""
index 1234567..abcdefg 100644
--- ""a/file\nwith\nnewlines.cs""
+++ ""b/file\nwith\nnewlines.cs""
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be("file\nwith\nnewlines.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesCarriageReturnEscape()
    {
        var gitDiff = @"diff --git ""a/file\rwith\rcarriage.cs"" ""b/file\rwith\rcarriage.cs""
index 1234567..abcdefg 100644
--- ""a/file\rwith\rcarriage.cs""
+++ ""b/file\rwith\rcarriage.cs""
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be("file\rwith\rcarriage.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesQuoteEscape()
    {
        var gitDiff = @"diff --git ""a/file\""with\""quotes.cs"" ""b/file\""with\""quotes.cs""
index 1234567..abcdefg 100644
--- ""a/file\""with\""quotes.cs""
+++ ""b/file\""with\""quotes.cs""
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be("file\"with\"quotes.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesBackslashEscape()
    {
        var gitDiff = @"diff --git ""a/file\\with\\backslash.cs"" ""b/file\\with\\backslash.cs""
index 1234567..abcdefg 100644
--- ""a/file\\with\\backslash.cs""
+++ ""b/file\\with\\backslash.cs""
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be("file\\with\\backslash.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesOctalEscape()
    {
        var gitDiff = @"diff --git ""a/src/\330\252\330\263\330\252.cs"" ""b/src/\330\252\330\263\330\252.cs""
index 1234567..abcdefg 100644
--- ""a/src/\330\252\330\263\330\252.cs""
+++ ""b/src/\330\252\330\263\330\252.cs""
@@ -1,1 +1,1 @@
-old line
+new line";

        var evidence = new CurrentCoverageEvidence();
        var result = evidence.CollectFrom(gitDiff, [], [], "test-session");

        result.ChangedFiles.Should().ContainSingle();
        result.ChangedFiles.First().Should().Be("src/تست.cs");
    }
}
