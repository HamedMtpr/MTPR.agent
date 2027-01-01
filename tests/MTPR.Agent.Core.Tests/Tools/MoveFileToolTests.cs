using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class MoveFileToolTests : WorkspaceTestBase
{
    private const string arguments = """{ "source": "src/Old.cs", "destination": "src/Orders/New.cs" }""";

    private readonly RecordingApprovalService approval = new();

    [Fact]
    public async Task ExecuteAsync_Should_MoveTheFile_AndCreateTheDirectory_When_Approved()
    {
        write("src/Old.cs", "content");

        var actual = await execute(arguments);

        var change = FileChanges.Moved("src/Old.cs", "src/Orders/New.cs");
        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("Moved 'src/Old.cs' to 'src/Orders/New.cs'.");
        actual.Changes.Should().Equal(change);
        File.Exists(PathOf("src/Old.cs")).Should().BeFalse();
        File.ReadAllText(PathOf("src/Orders/New.cs")).Should().Be("content");
        approval.Requests.Should().Equal(("move_file", "Move 'src/Old.cs' to 'src/Orders/New.cs'."));
        approval.Changes.Should().ContainSingle().Which.Should().Equal(change);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheFile_When_Denied()
    {
        write("src/Old.cs", "content");
        var tool = new MoveFileTool(PathPolicy, new StubApprovalService(approved: false));

        var actual = await tool.ExecuteAsync(CreateCall("move_file", arguments), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Denied, "The user denied moving 'src/Old.cs'."));
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
        Directory.Exists(PathOf("src/Orders")).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_SourceDoesNotExist()
    {
        var actual = await execute(arguments);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The file 'src/Old.cs' does not exist."));
        approval.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndKeepTheDirectory_When_SourceIsADirectory()
    {
        write("src/Old.cs", "content");

        var actual = await execute("""{ "source": "src", "destination": "source" }""");

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "'src' is a directory. Only files can be moved."));
        approval.Requests.Should().BeEmpty();
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
        Directory.Exists(PathOf("source")).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_OverwriteNothing_When_DestinationIsAFile()
    {
        write("src/Old.cs", "old");
        write("src/Orders/New.cs", "kept");

        var actual = await execute(arguments);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "'src/Orders/New.cs' already exists. Nothing is overwritten."));
        File.ReadAllText(PathOf("src/Orders/New.cs")).Should().Be("kept");
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_DestinationIsADirectory()
    {
        write("src/Old.cs", "old");
        Directory.CreateDirectory(PathOf("src/Orders/New.cs"));

        var actual = await execute(arguments);

        actual.Status.Should().Be(ToolStatus.Failed);
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
    }

    [Theory]
    [InlineData("""{ "source": "../outside.cs", "destination": "inside.cs" }""")]
    [InlineData("""{ "source": "src/Old.cs", "destination": "../outside.cs" }""")]
    public async Task ExecuteAsync_Should_Throw_When_APathIsOutsideTheWorkspace(string json)
    {
        write("src/Old.cs", "old");

        var act = () => execute(json);

        await act.Should().ThrowAsync<PolicyViolationException>();
        File.Exists(PathOf("src/Old.cs")).Should().BeTrue();
    }

    private Task<ToolResult> execute(string json) =>
        new MoveFileTool(PathPolicy, approval).ExecuteAsync(CreateCall("move_file", json), TestContext.Current.CancellationToken);

    private void write(string relativePath, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(relativePath))!);
        File.WriteAllText(PathOf(relativePath), content);
    }
}
