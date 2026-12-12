using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class ReadFileToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ReturnContent_When_FileExists()
    {
        await File.WriteAllTextAsync(PathOf("a.txt"), "hello", TestContext.Current.CancellationToken);
        var tool = new ReadFileTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("read_file", """{ "path": "a.txt" }"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("hello");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatThePathIsADirectory_AndWhatListsIt()
    {
        // A run with a real model showed it: on Windows the system answers a directory with a denied access and with its full path.
        Directory.CreateDirectory(PathOf("tests/App.Tests"));
        var tool = new ReadFileTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("read_file", """{ "path": "tests/App.Tests" }"""), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "'tests/App.Tests' is a directory. Use list_directory to see what it holds."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_NameAMissingFile_AsTheModelNamedIt()
    {
        var tool = new ReadFileTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("read_file", """{ "path": "src/None.cs" }"""), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The file 'src/None.cs' does not exist."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathEscapesWorkspace()
    {
        var tool = new ReadFileTool(PathPolicy);

        var act = () => tool.ExecuteAsync(CreateCall("read_file", """{ "path": "../x" }"""), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Fact]
    public void Definition_Should_BeNamedReadFile()
    {
        new ReadFileTool(PathPolicy).Definition.Name.Should().Be("read_file");
    }
}
