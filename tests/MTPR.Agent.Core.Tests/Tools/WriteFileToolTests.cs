using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class WriteFileToolTests : WorkspaceTestBase
{
    private const string arguments =
        """
        {
          "path": "sub/b.txt",
          "content": "data"
        }
        """;

    [Fact]
    public async Task ExecuteAsync_Should_WriteFile_When_Approved()
    {
        var approval = new StubApprovalService(approved: true);
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        (await File.ReadAllTextAsync(PathOf("sub/b.txt"), TestContext.Current.CancellationToken)).Should().Be("data");
        approval.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheWholeFile_When_ItIsNew()
    {
        var approval = new RecordingApprovalService();
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        var change = FileChanges.Added("sub/b.txt", "data");
        approval.Requests.Should().Equal(("write_file", "Write 4 characters to 'sub/b.txt'."));
        approval.Changes.Should().ContainSingle().Which.Should().Equal(change);
        actual.Changes.Should().Equal(change);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheDifference_When_TheFileExists()
    {
        await write([.. "before"u8]);
        var approval = new RecordingApprovalService();
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        var change = FileChanges.Modified("sub/b.txt", "before", "data");
        approval.Changes.Should().ContainSingle().Which.Should().Equal(change);
        actual.Changes.Should().Equal(change);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteAsync_Should_ReportNoChange_When_TheExistingContentIsWrittenAgain(bool marked)
    {
        byte[] mark = marked ? [.. Encoding.UTF8.Preamble] : [];
        await write([.. mark, .. "data"u8]);
        File.SetLastWriteTimeUtc(PathOf("sub/b.txt"), new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc));
        var written = File.GetLastWriteTimeUtc(PathOf("sub/b.txt"));
        var approval = new RecordingApprovalService();
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        // There is nothing that the user could approve, and nothing that a build would have to see.
        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("'sub/b.txt' has this content already, so the call changed nothing.");
        actual.Changes.Should().BeEmpty();
        approval.Requests.Should().BeEmpty();
        (await read()).Should().Equal([.. mark, .. "data"u8]);
        File.GetLastWriteTimeUtc(PathOf("sub/b.txt")).Should().Be(written);
    }

    [Fact]
    public async Task ExecuteAsync_Should_CreateAnEmptyFile_When_NoneExists()
    {
        var approval = new RecordingApprovalService();
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(CreateCall("write_file", """{ "path": "sub/b.txt", "content": "" }"""), TestContext.Current.CancellationToken);

        // A file without content is not the same as no file.
        actual.Changes.Should().Equal(FileChanges.Added("sub/b.txt", string.Empty));
        approval.Requests.Should().ContainSingle();
        (await read()).Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndKeepTheDirectory_When_PathIsADirectory()
    {
        await write([.. "before"u8]);
        var approval = new RecordingApprovalService();
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(
            CreateCall("write_file", """{ "path": "sub", "content": "data" }"""),
            TestContext.Current.CancellationToken);

        // The user is not asked for something that the system refuses afterwards.
        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "'sub' is a directory. Only files can be written."));
        approval.Requests.Should().BeEmpty();
        (await read()).Should().Equal([.. "before"u8]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepWhatSomebodyWrote_When_TheFileChangedWhileTheUserWasAsked()
    {
        await write([.. "before"u8]);
        var approval = new RecordingApprovalService { WhileWaiting = () => File.WriteAllText(PathOf("sub/b.txt"), "mine") };
        var tool = new WriteFileTool(PathPolicy, approval);
        var call = CreateCall("write_file", arguments);

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(FileChanges.Outdated(call, "sub/b.txt"));
        (await read()).Should().Equal([.. "mine"u8]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepAFile_When_SomebodyCreatedItWhileTheUserWasAsked()
    {
        Directory.CreateDirectory(PathOf("sub"));
        var approval = new RecordingApprovalService { WhileWaiting = () => File.WriteAllText(PathOf("sub/b.txt"), "mine") };
        var tool = new WriteFileTool(PathPolicy, approval);

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Changes.Should().BeEmpty();
        (await read()).Should().Equal([.. "mine"u8]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotWrite_When_Denied()
    {
        var tool = new WriteFileTool(PathPolicy, new StubApprovalService(approved: false));

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Denied);
        actual.Changes.Should().BeEmpty();
        File.Exists(PathOf("sub/b.txt")).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteAsync_Should_LeaveTheByteOrderMarkOfTheFileAsItIs(bool marked)
    {
        byte[] mark = marked ? [.. Encoding.UTF8.Preamble] : [];
        await write([.. mark, .. "before"u8]);
        var tool = new WriteFileTool(PathPolicy, new StubApprovalService(approved: true));

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        (await read()).Should().Equal([.. mark, .. "data"u8]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepWindowsLineEndings_When_TheModelWritesLineFeeds()
    {
        await write([.. "one\r\ntwo\r\nthree\r\n"u8]);
        var approval = new RecordingApprovalService();

        var actual = await execute(approval, "one\n2\nthree\n");

        // Only the line that the model wrote anew is another one, for the user who approves it and for whoever compares the file later.
        var change = FileChanges.Modified("sub/b.txt", "one\ntwo\nthree\n", "one\n2\nthree\n");
        approval.Requests.Should().Equal(("write_file", "Write 15 characters to 'sub/b.txt'."));
        approval.Changes.Should().ContainSingle().Which.Should().Equal(change);
        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("Wrote 15 characters to 'sub/b.txt'. The file keeps its line endings.");
        actual.Changes.Should().Equal(change);
        (await read()).Should().Equal([.. "one\r\n2\r\nthree\r\n"u8]);
    }

    [Theory]
    [InlineData("one\r\ntwo\r\n")]
    [InlineData("one\r\ntwo\r\nthree\n")]
    [InlineData("one\r\ntwo\nthree\n")]
    public async Task ExecuteAsync_Should_ReportNoChange_When_TheLinesOfTheFileAreWrittenAgain(string existing)
    {
        await write(Encoding.UTF8.GetBytes(existing));
        var approval = new RecordingApprovalService();

        var copied = await execute(approval, existing);
        var written = await execute(approval, existing.ReplaceLineEndings("\n"));

        // Another line ending in every line would be a change that nobody asked for, and it would pass for the one that was asked for.
        copied.Should().BeEquivalentTo(FileChanges.Unchanged(call(existing), "sub/b.txt"));
        written.Status.Should().Be(ToolStatus.Succeeded);
        written.Content.Should().Be("'sub/b.txt' has this content already, so the call changed nothing. The file keeps its line endings.");
        written.Changes.Should().BeEmpty();
        approval.Requests.Should().BeEmpty();
        (await read()).Should().Equal(Encoding.UTF8.GetBytes(existing));
    }

    [Theory]
    [InlineData("one\r\ntwo\r\nthree\n", "1\ntwo\nthree\n", "1\r\ntwo\r\nthree\r\n")]
    [InlineData("one\r\ntwo\r\n", "1\r\ntwo\n", "1\r\ntwo\r\n")]
    [InlineData("one\r\ntwo\n", "1\ntwo\n", "1\ntwo\n")]
    [InlineData("one", "1\ntwo\n", "1\ntwo\n")]
    public async Task ExecuteAsync_Should_EndTheLinesLikeMostLinesOfTheFile(string existing, string content, string expected)
    {
        await write(Encoding.UTF8.GetBytes(existing));

        var actual = await execute(new StubApprovalService(approved: true), content);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        (await read()).Should().Equal(Encoding.UTF8.GetBytes(expected));
    }

    [Fact]
    public async Task ExecuteAsync_Should_WriteWindowsLineEndings_When_TheModelAsksForThem()
    {
        await write([.. "one\ntwo\n"u8]);

        var actual = await execute(new StubApprovalService(approved: true), "one\r\ntwo\r\n");

        // The lines are the same. What the model wrote says nevertheless how they shall end, which a line feed does not.
        actual.Content.Should().Be("Wrote 10 characters to 'sub/b.txt'.");
        actual.Changes.Should().Equal(FileChanges.Modified("sub/b.txt", "one\ntwo\n", "one\r\ntwo\r\n"));
        (await read()).Should().Equal([.. "one\r\ntwo\r\n"u8]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReplaceAFile_AndSayThatTheDifferenceIsNotShown_When_ItIsNoUtf8Text()
    {
        await write([0xFF, 0xFE, 0x41, 0x00]);
        var tool = new WriteFileTool(PathPolicy, new StubApprovalService(approved: true));

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Changes.Should().Equal(FileChanges.Modified("sub/b.txt", null, "data"));
        (await read()).Should().Equal([.. "data"u8]);
    }

    private static ToolCall call(string content) => CreateCall("write_file", JsonSerializer.Serialize(new { path = "sub/b.txt", content }));

    private Task<ToolResult> execute(IApprovalService approval, string content) =>
        new WriteFileTool(PathPolicy, approval).ExecuteAsync(call(content), TestContext.Current.CancellationToken);

    private Task<byte[]> read() => File.ReadAllBytesAsync(PathOf("sub/b.txt"), TestContext.Current.CancellationToken);

    private Task write(byte[] content)
    {
        Directory.CreateDirectory(PathOf("sub"));

        return File.WriteAllBytesAsync(PathOf("sub/b.txt"), content, TestContext.Current.CancellationToken);
    }
}
