using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Models.Repositories;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Analyzers;

public sealed partial class GitDiffAnalyzerTests : UnitTest
{
    [Fact]
    public async Task AnalyzeDiffAsync_HandlesHeaderWithoutTrailingNewline()
    {
        var runner = new FakeCommandRunner("diff --git a/file.cs b/file.cs");

        var diffs = await new GitDiffAnalyzer(runner).AnalyzeDiffAsync("/workspace", null, TestContext.Current.CancellationToken);

        diffs.Should().ContainSingle().Which.Path.Should().Be("file.cs");
    }

    [Fact]
    public async Task AnalyzeDiffAsync_HandlesCopiedFilesAndMalformedHeaders()
    {
        var runner = new FakeCommandRunner(
            "unrelated text\ndiff --git malformed\n" +
            "diff --git a/old.cs b/new.cs\ncopy from old.cs\ncopy to new.cs\n" +
            "diff --git a/file.cs b/file.cs\n--- a/file.cs\n+++ b/file.cs\n" +
            "@@ invalid @@\n@@ -1 +1 @@\n-old\n+new\n\\ No newline at end of file\n");

        var diffs = await new GitDiffAnalyzer(runner).AnalyzeDiffAsync("/workspace", null, TestContext.Current.CancellationToken);

        diffs.Should().HaveCount(2);
        diffs[0].ChangeType.Should().Be(FileChangeType.Copied);
        diffs[1].Hunks.Should().ContainSingle();
        diffs[1].Hunks[0].OldCount.Should().Be(1);
        diffs[1].Hunks[0].NewCount.Should().Be(1);
        diffs[1].AddedLines.Should().Be(1);
        diffs[1].DeletedLines.Should().Be(1);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithAddedFile_ReturnsFileDiff()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/newfile.cs b/newfile.cs\n" +
            "new file mode 100644\n" +
            "index 0000000..1234567\n" +
            "--- /dev/null\n" +
            "+++ b/newfile.cs\n" +
            "@@ -0,0 +1,5 @@\n" +
            "+namespace Test;\n" +
            "+public class NewClass\n" +
            "+{\n" +
            "+}\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].Path.Should().Be("newfile.cs");
        diffs[0].ChangeType.Should().Be(FileChangeType.Added);
        diffs[0].AddedLines.Should().Be(4);
        diffs[0].DeletedLines.Should().Be(0);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithModifiedFile_ReturnsFileDiff()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/existing.cs b/existing.cs\n" +
            "index 1234567..abcdefg 100644\n" +
            "--- a/existing.cs\n" +
            "+++ b/existing.cs\n" +
            "@@ -1,5 +1,6 @@\n" +
            " namespace Test;\n" +
            " public class Existing\n" +
            " {\n" +
            "+    public void NewMethod() { }\n" +
            " }\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].Path.Should().Be("existing.cs");
        diffs[0].ChangeType.Should().Be(FileChangeType.Modified);
        diffs[0].AddedLines.Should().Be(1);
        diffs[0].DeletedLines.Should().Be(0);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithDeletedFile_ReturnsFileDiff()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/removed.cs b/removed.cs\n" +
            "deleted file mode 100644\n" +
            "index 1234567..0000000\n" +
            "--- a/removed.cs\n" +
            "+++ /dev/null\n" +
            "@@ -1,5 +0,0 @@\n" +
            "-namespace Test;\n" +
            "-public class Removed\n" +
            "-{\n" +
            "-}\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].Path.Should().Be("removed.cs");
        diffs[0].ChangeType.Should().Be(FileChangeType.Deleted);
        diffs[0].AddedLines.Should().Be(0);
        diffs[0].DeletedLines.Should().Be(4);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithRenamedFile_ReturnsFileDiff()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/oldname.cs b/newname.cs\n" +
            "similarity index 100%\n" +
            "rename from oldname.cs\n" +
            "rename to newname.cs\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].Path.Should().Be("newname.cs");
        diffs[0].OldPath.Should().Be("oldname.cs");
        diffs[0].ChangeType.Should().Be(FileChangeType.Renamed);
        diffs[0].AddedLines.Should().Be(0);
        diffs[0].DeletedLines.Should().Be(0);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithMultipleHunks_CombinesLineCounts()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/file.cs b/file.cs\n" +
            "index 1234567..abcdefg 100644\n" +
            "--- a/file.cs\n" +
            "+++ b/file.cs\n" +
            "@@ -1,3 +1,4 @@\n" +
            " line 1\n" +
            "+added line 1\n" +
            " line 2\n" +
            " line 3\n" +
            "@@ -10,3 +11,2 @@\n" +
            " line 10\n" +
            "-removed line\n" +
            " line 11\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].AddedLines.Should().Be(1);
        diffs[0].DeletedLines.Should().Be(1);
        diffs[0].Hunks.Should().HaveCount(2);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithMultipleFiles_ReturnsAllDiffs()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/file1.cs b/file1.cs\n" +
            "index 1234567..abcdefg 100644\n" +
            "--- a/file1.cs\n" +
            "+++ b/file1.cs\n" +
            "@@ -1,1 +1,2 @@\n" +
            " line 1\n" +
            "+line 2\n" +
            "diff --git a/file2.cs b/file2.cs\n" +
            "index 2345678..bcdefgh 100644\n" +
            "--- a/file2.cs\n" +
            "+++ b/file2.cs\n" +
            "@@ -1,2 +1,1 @@\n" +
            " line 1\n" +
            "-line 2\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().HaveCount(2);
        diffs[0].Path.Should().Be("file1.cs");
        diffs[0].AddedLines.Should().Be(1);
        diffs[1].Path.Should().Be("file2.cs");
        diffs[1].DeletedLines.Should().Be(1);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithEmptyDiff_ReturnsEmptyList()
    {
        var commandRunner = new FakeCommandRunner("");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithTargetBranch_UsesCorrectCommand()
    {
        var commandRunner = new FakeCommandRunner("");

        var sut = new GitDiffAnalyzer(commandRunner);

        await sut.AnalyzeDiffAsync("/workspace", "main", CancellationToken.None);

        commandRunner.LastCommand.Should().Contain("main");
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WhenCommandFails_ThrowsInvalidOperationException()
    {
        var commandRunner = new FailingCommandRunner();

        var sut = new GitDiffAnalyzer(commandRunner);

        var act = async () => await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task AnalyzeDiffAsync_ParsesHunkHeader_ExtractsLineRanges()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/file.cs b/file.cs\n" +
            "index 1234567..abcdefg 100644\n" +
            "--- a/file.cs\n" +
            "+++ b/file.cs\n" +
            "@@ -10,5 +12,8 @@ namespace Test\n" +
            " context\n" +
            "+added\n" +
            " context\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].Hunks.Should().ContainSingle();
        diffs[0].Hunks[0].OldStart.Should().Be(10);
        diffs[0].Hunks[0].OldCount.Should().Be(5);
        diffs[0].Hunks[0].NewStart.Should().Be(12);
        diffs[0].Hunks[0].NewCount.Should().Be(8);
    }

    [Fact]
    public async Task AnalyzeDiffAsync_WithBinaryFile_SkipsContent()
    {
        var commandRunner = new FakeCommandRunner(
            "diff --git a/image.png b/image.png\n" +
            "index 1234567..abcdefg 100644\n" +
            "Binary files a/image.png and b/image.png differ\n");

        var sut = new GitDiffAnalyzer(commandRunner);

        var diffs = await sut.AnalyzeDiffAsync("/workspace", null, CancellationToken.None);

        diffs.Should().ContainSingle();
        diffs[0].Path.Should().Be("image.png");
        diffs[0].ChangeType.Should().Be(FileChangeType.Modified);
        diffs[0].Hunks.Should().BeEmpty();
    }
}
