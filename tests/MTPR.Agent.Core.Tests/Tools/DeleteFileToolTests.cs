using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class DeleteFileToolTests : WorkspaceTestBase
{
    private const string arguments = """{ "path": "src/Old.cs" }""";

    private readonly RecordingApprovalService approval = new();

    [Fact]
    public async Task ExecuteAsync_Should_DeleteTheFile_When_Approved()
    {
        write("src/Old.cs");

        var actual = await execute(arguments);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("Deleted 'src/Old.cs'.");
        File.Exists(PathOf("src/Old.cs")).Should().BeFalse();
        approval.Requests.Should().Equal(("delete_file", "Delete 'src/Old.cs'."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowWhatIsLost()
    {
        write("src/Old.cs");

        var actual = await execute(arguments);

        var change = FileChanges.Deleted("src/Old.cs", "content");
        approval.Changes.Should().ContainSingle().Which.Should().Equal(change);
        actual.Changes.Should().Equal(change);
    }

    [Fact]
    public async Task ExecuteAsync_Should_DeleteAFile_AndSayThatItsContentIsNotShown_When_ItIsNoUtf8Text()
    {
        write("src/Old.cs");
        await File.WriteAllBytesAsync(PathOf("src/Old.cs"), [0xFF, 0xFE, 0x41, 0x00], TestContext.Current.CancellationToken);

        var actual = await execute(arguments);

        actual.Changes.Should().Equal(FileChanges.Deleted("src/Old.cs", null));
        File.Exists(PathOf("src/Old.cs")).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheFile_When_ItChangedWhileTheUserWasAsked()
    {
        write("src/Old.cs");
        approval.WhileWaiting = () => File.WriteAllText(PathOf("src/Old.cs"), "mine");

        var actual = await execute(arguments);

        actual.Should().BeEquivalentTo(FileChanges.Outdated(CreateCall("delete_file", arguments), "src/Old.cs"));
        File.ReadAllText(PathOf("src/Old.cs")).Should().Be("mine");
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheFile_When_Denied()
    {
        write("src/Old.cs");
        var tool = new DeleteFileTool(PathPolicy, new StubApprovalService(approved: false));

        var actual = await tool.ExecuteAsync(CreateCall("delete_file", arguments), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Denied, "The user denied deleting 'src/Old.cs'."));
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_FileDoesNotExist()
    {
        var actual = await execute(arguments);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The file 'src/Old.cs' does not exist."));
        approval.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndKeepTheDirectory_When_PathIsADirectory()
    {
        write("src/Old.cs");

        var actual = await execute("""{ "path": "src" }""");

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "'src' is a directory. Only files can be deleted."));
        approval.Requests.Should().BeEmpty();
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var act = () => execute("""{ "path": "../outside.cs" }""");

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    private Task<ToolResult> execute(string json) =>
        new DeleteFileTool(PathPolicy, approval).ExecuteAsync(CreateCall("delete_file", json), TestContext.Current.CancellationToken);

    private void write(string relativePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(relativePath))!);
        File.WriteAllText(PathOf(relativePath), "content");
    }
}
