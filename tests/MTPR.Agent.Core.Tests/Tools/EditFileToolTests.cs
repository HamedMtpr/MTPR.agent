using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class EditFileToolTests : WorkspaceTestBase
{
    private const string file = "src/Order.cs";

    private readonly RecordingApprovalService approval = new();

    [Fact]
    public async Task ExecuteAsync_Should_ReplaceTheText_When_ItOccursOnce()
    {
        write("class Order\n{\n    int total;\n}\n");

        var actual = await execute(edit("int total;", "decimal total;"));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("Applied 1 edit(s) to 'src/Order.cs'.");
        read().Should().Be("class Order\n{\n    decimal total;\n}\n");
        approval.Requests.Should().Equal(("edit_file", "Apply 1 edit(s) to 'src/Order.cs'."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheDifferenceOfAllItsEdits()
    {
        write("one\ntwo\nthree\n");

        var actual = await execute(edit("one", "1"), edit("three", "3"));

        var change = FileChanges.Modified(file, "one\ntwo\nthree\n", "1\ntwo\n3\n");
        approval.Changes.Should().ContainSingle().Which.Should().Equal(change);
        actual.Changes.Should().Equal(change);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepWhatSomebodyWrote_When_TheFileChangedWhileTheUserWasAsked()
    {
        write("old");
        approval.WhileWaiting = () => write("old and mine");

        var actual = await execute(edit("old", "new"));

        actual.Should().BeEquivalentTo(FileChanges.Outdated(call(), file));
        read().Should().Be("old and mine");
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task ExecuteAsync_Should_ReportNoChange_When_OldAndNewTextAreEqual(string lineEnding)
    {
        const string text = "if (quantity == 0)\n    return 10;";
        write(text.ReplaceLineEndings(lineEnding));
        var written = ageFile();

        var actual = await execute(edit(text, text));

        // There is nothing that the user could approve, and nothing that a build would have to see.
        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("'src/Order.cs' has this content already, so the call changed nothing.");
        actual.Changes.Should().BeEmpty();
        approval.Requests.Should().BeEmpty();
        read().Should().Be(text.ReplaceLineEndings(lineEnding));
        File.GetLastWriteTimeUtc(PathOf(file)).Should().Be(written);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReportNoChange_When_TheEditsCancelEachOther()
    {
        write("return 10;");
        var written = ageFile();

        var actual = await execute(edit("return 10;", "return 20;"), edit("return 20;", "return 10;"));

        actual.Should().BeEquivalentTo(FileChanges.Unchanged(call(), file));
        approval.Requests.Should().BeEmpty();
        read().Should().Be("return 10;");
        File.GetLastWriteTimeUtc(PathOf(file)).Should().Be(written);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ApplyTheEditsInTheirOrder()
    {
        write("a b c");

        var actual = await execute(edit("a", "b"), edit("b b", "x"), edit("x c", "done"));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read().Should().Be("done");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReplaceEveryOccurrence_When_ReplaceAllIsSet()
    {
        write("old old old");

        var actual = await execute(edit("old", "new", replaceAll: true));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read().Should().Be("new new new");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndChangeNothing_When_TheTextOccursSeveralTimes()
    {
        write("old old");

        var actual = await execute(edit("old", "new"));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be(
            "Edit 1 of 'src/Order.cs' was not applied: 'old_text' occurs 2 times. Add neighbouring lines to make it unique, or set 'replace_all'. No edit was applied.");
        read().Should().Be("old old");
        approval.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_ApplyNoEdit_When_ALaterEditDoesNotMatch()
    {
        write("first second");

        var actual = await execute(edit("first", "1"), edit("third", "3"));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("Edit 2 of 'src/Order.cs' was not applied: 'old_text' was not found.");
        read().Should().Be("first second");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_OldTextIsEmpty()
    {
        write("content");

        var actual = await execute(edit(string.Empty, "new"));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("'old_text' must not be empty.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_NoEditIsGiven()
    {
        write("content");

        var actual = await execute();

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "At least one edit is required."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_FileDoesNotExist()
    {
        var actual = await execute(edit("a", "b"));

        actual.Should().Be(new ToolResult(
            "call-1",
            ToolStatus.Failed,
            "The file 'src/Order.cs' does not exist. Use write_file to create a file."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndKeepTheDirectory_When_PathIsADirectory()
    {
        Directory.CreateDirectory(PathOf(file));

        var actual = await execute(edit("a", "b"));

        // Nothing tells the model to create a file where a directory is.
        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "'src/Order.cs' is a directory. Only files can be edited."));
        approval.Requests.Should().BeEmpty();
        Directory.Exists(PathOf(file)).Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_MatchAndWriteWindowsLineEndings_When_FileUsesThem()
    {
        write("one\r\ntwo\r\nthree\r\n");

        // The model writes line feeds, whatever the file uses.
        var actual = await execute(edit("one\ntwo\n", "1\n2\n"));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read().Should().Be("1\r\n2\r\nthree\r\n");
    }

    [Fact]
    public async Task ExecuteAsync_Should_MatchLineFeeds_When_EditIsWrittenWithWindowsLineEndings()
    {
        write("one\ntwo\n");

        var actual = await execute(edit("one\r\ntwo", "1\r\n2"));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read().Should().Be("1\n2\n");
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheByteOrderMark()
    {
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllBytesAsync(PathOf(file), [.. Encoding.UTF8.Preamble, .. "größe"u8], TestContext.Current.CancellationToken);

        var actual = await execute(edit("größe", "Größe"));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        (await File.ReadAllBytesAsync(PathOf(file), TestContext.Current.CancellationToken))
            .Should().Equal([.. Encoding.UTF8.Preamble, .. "Größe"u8]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndLeaveTheFile_When_ItIsNotUtf8Text()
    {
        byte[] bytes = [0xFF, 0xFE, 0x41, 0x00];
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllBytesAsync(PathOf(file), bytes, TestContext.Current.CancellationToken);

        var actual = await execute(edit("A", "B"));

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The file 'src/Order.cs' is not UTF-8 text and cannot be edited."));
        (await File.ReadAllBytesAsync(PathOf(file), TestContext.Current.CancellationToken)).Should().Equal(bytes);
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotChangeTheFile_When_Denied()
    {
        write("old");
        var tool = new EditFileTool(PathPolicy, new StubApprovalService(approved: false));

        var actual = await tool.ExecuteAsync(call(edit("old", "new")), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Denied, "The user denied editing 'src/Order.cs'."));
        read().Should().Be("old");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var tool = new EditFileTool(PathPolicy, approval);
        var outside = CreateCall("edit_file", """{ "path": "../outside.cs", "edits": [] }""");

        var act = () => tool.ExecuteAsync(outside, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    private static object edit(string oldText, string newText, bool replaceAll = false) =>
        new { old_text = oldText, new_text = newText, replace_all = replaceAll };

    private static ToolCall call(params object[] edits) =>
        CreateCall("edit_file", JsonSerializer.Serialize(new { path = file, edits }));

    private Task<ToolResult> execute(params object[] edits) =>
        new EditFileTool(PathPolicy, approval).ExecuteAsync(call(edits), TestContext.Current.CancellationToken);

    private void write(string content)
    {
        Directory.CreateDirectory(PathOf("src"));
        File.WriteAllText(PathOf(file), content);
    }

    private string read() => File.ReadAllText(PathOf(file));

    /// <returns>The time that the file was written at, as the file system keeps it. Whoever writes the file now gives it another one.</returns>
    private DateTime ageFile()
    {
        File.SetLastWriteTimeUtc(PathOf(file), new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc));

        return File.GetLastWriteTimeUtc(PathOf(file));
    }
}
