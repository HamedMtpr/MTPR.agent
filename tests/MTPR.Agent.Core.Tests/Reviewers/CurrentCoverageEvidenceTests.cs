using System.Reflection;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageEvidenceTests : UnitTest
{
    [Fact]
    public void ExtractChangedFiles_DecodesTabEscape()
    {
        var gitDiff = @"diff --git ""a/file\twith\ttabs.cs"" ""b/file\twith\ttabs.cs""
index 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("file\twith\ttabs.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesNewlineEscape()
    {
        var gitDiff = @"diff --git ""a/file\nwith\nnewlines.cs"" ""b/file\nwith\nnewlines.cs""
index 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("file\nwith\nnewlines.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesCarriageReturnEscape()
    {
        var gitDiff = @"diff --git ""a/file\rwith\rcarriage.cs"" ""b/file\rwith\rcarriage.cs""
index 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("file\rwith\rcarriage.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesQuoteEscape()
    {
        var gitDiff = @"diff --git ""a/file\""with\""quotes.cs"" ""b/file\""with\""quotes.cs""
index 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("file\"with\"quotes.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesBackslashEscape()
    {
        var gitDiff = @"diff --git ""a/file\\with\\backslash.cs"" ""b/file\\with\\backslash.cs""
index 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("file\\with\\backslash.cs");
    }

    [Fact]
    public void ExtractChangedFiles_DecodesOctalEscape()
    {
        var gitDiff = @"diff --git ""a/src/\330\252\330\263\330\252.cs"" ""b/src/\330\252\330\263\330\252.cs""
index 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("src/تست.cs");
    }

    [Fact]
    public void ExtractChangedFiles_HandlesDirectUtf8Characters()
    {
        // Simulates Git with core.quotePath=false outputting UTF-8 characters directly in quotes
        var gitDiff = "diff --git \"a/src/فایل.cs\" \"b/src/فایل.cs\"\nindex 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("src/فایل.cs");
    }

    [Fact]
    public void ExtractChangedFiles_HandlesSurrogatePairs()
    {
        // Simulates Git with paths containing emoji or other non-BMP Unicode characters
        // Using musical note emoji (U+1F3B5) which is encoded as surrogate pair in UTF-16
        var gitDiff = "diff --git \"a/src/test🎵file.cs\" \"b/src/test🎵file.cs\"\nindex 1234567..abcdefg 100644";

        var files = new HashSet<string>();
        InvokeExtractChangedFiles(gitDiff, files);

        files.Should().ContainSingle();
        files.First().Should().Be("src/test🎵file.cs");
    }

    [Fact]
    public void Format_ThrowsWhen_ChangedFileNotInCoverage()
    {
        // Arrange: Create a scenario where Calculator.cs is changed but not in coverage
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        
        try
        {
            // Create a production file
            var srcDir = Path.Combine(tempDir, "src");
            Directory.CreateDirectory(srcDir);
            var calculatorPath = Path.Combine(srcDir, "Calculator.cs");
            File.WriteAllText(calculatorPath, "public static class Calculator { public static int Add(int a, int b) => a + b; }");
            
            // Create coverage XML without Calculator.cs
            var coverageXml = "<?xml version=\"1.0\"?>" +
                "<coverage lines-valid=\"10\" lines-covered=\"10\" branches-valid=\"5\" branches-covered=\"5\" line-rate=\"1.0\" branch-rate=\"1.0\">" +
                "<sources>" +
                "<source>" + srcDir + "</source>" +
                "</sources>" +
                "<packages>" +
                "<package name=\"TestPackage\">" +
                "<classes>" +
                "<class name=\"OtherClass\" filename=\"OtherFile.cs\">" +
                "<lines>" +
                "<line number=\"1\" hits=\"1\"/>" +
                "</lines>" +
                "</class>" +
                "</classes>" +
                "</package>" +
                "</packages>" +
                "</coverage>";
            
            // Create session WITHOUT adding Calculator.cs to ChangedPaths
            // This simulates a file detected only from Git diff
            var session = new MTPR.Agent.Core.Models.Coding.CodingSession();
            
            // Create a staged diff for Calculator.cs
            var stagedDiff = "diff --git a/src/Calculator.cs b/src/Calculator.cs\n" +
                "new file mode 100644\n" +
                "index 0000000..1234567\n" +
                "--- /dev/null\n" +
                "+++ b/src/Calculator.cs\n" +
                "@@ -0,0 +1,1 @@\n" +
                "+public static class Calculator { public static int Add(int a, int b) => a + b; }\n";
            
            var changes = new MTPR.Agent.Core.Models.Coding.ReviewChangeInput(
                stagedDiff,
                string.Empty,
                [],
                string.Empty
            );
            
            var coverage = new MTPR.Agent.Core.Models.Coding.CoverageEvidence(
                changes,
                [coverageXml]
            );
            
            session.RecordTests(true, 1);
            session.SetTestCoverage(coverage);
            
            // Act & Assert
            var act = () => CurrentCoverageEvidence.Format(session, changes, tempDir);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("Coverage is missing for one or more changed production files.");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    private static void InvokeExtractChangedFiles(string diff, HashSet<string> files)
    {
        var method = typeof(CurrentCoverageEvidence)
            .GetMethod("extractChangedFiles", BindingFlags.NonPublic | BindingFlags.Static);
        
        method.Should().NotBeNull("extractChangedFiles method should exist");
        method!.Invoke(null, new object[] { diff, files });
    }
}
