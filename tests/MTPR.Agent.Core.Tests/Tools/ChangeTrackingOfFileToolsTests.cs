using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// The real file tools behind the tracking of their changes: what they leave behind is what the session knows, and not that they succeeded.
/// </summary>
public sealed class ChangeTrackingOfFileToolsTests : WorkspaceTestBase
{
    private const string file = "src/Order.cs";

    private readonly CodingSession session = new();
    private readonly RecordingApprovalService approval = new();

    public ChangeTrackingOfFileToolsTests()
    {
        Directory.CreateDirectory(PathOf("src"));
        File.WriteAllText(PathOf(file), "return 10;");
        session.RecordBuild(true);
    }

    [Fact]
    public async Task ACall_Should_BeAChange_When_ItLeavesAnotherContentBehind()
    {
        var created = await write("src/Refund.cs", "return 1;");
        var written = await write("src/Refund.cs", "return 2;");
        var edited = await edit(file, ("return 10;", "return 20;"));
        var moved = await move(file, "src/Price.cs");
        var deleted = await delete("src/Price.cs");

        foreach (var result in (ToolResult[])[created, written, edited, moved, deleted])
        {
            result.Status.Should().Be(ToolStatus.Succeeded, result.Content);
            result.Changes.Should().ContainSingle();
        }

        // A file that moved is gone at one place and new at another one.
        session.ChangedPaths.Should().Equal("src/Refund.cs", "src/Refund.cs", file, file, "src/Price.cs", "src/Price.cs");
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Fact]
    public async Task ACall_Should_BeNoChange_When_ItLeavesTheContentAsItWas()
    {
        var replaced = await edit(file, ("return 10;", "return 10;"));
        var takenBack = await edit(file, ("return 10;", "return 20;"), ("return 20;", "return 10;"));
        var written = await write(file, "return 10;");

        foreach (var result in (ToolResult[])[replaced, takenBack, written])
        {
            result.Status.Should().Be(ToolStatus.Succeeded);
            result.Changes.Should().BeEmpty();
        }

        expectNoChange("return 10;");
    }

    [Fact]
    public async Task ACall_Should_BeNoChange_When_ItWritesLineFeedsIntoAFileWithWindowsLineEndings()
    {
        const string content = "if (quantity == 0)\r\n    return 10;\r\n";
        const string lines = "if (quantity == 0)\n    return 10;\n";
        File.WriteAllText(PathOf(file), content);

        var written = await write(file, lines);
        var edited = await edit(file, (lines, lines));

        foreach (var result in (ToolResult[])[written, edited])
        {
            result.Status.Should().Be(ToolStatus.Succeeded);
            result.Changes.Should().BeEmpty();
        }

        // A model writes nothing but line feeds. They say what the lines are and not that they shall end differently.
        expectNoChange(content);
    }

    [Fact]
    public async Task ACall_Should_BeNoChange_When_ItNamesADirectory()
    {
        var written = await write("src", "return 20;");
        var edited = await edit("src", ("10", "20"));
        var moved = await move("src", "lib");
        var deleted = await delete("src");

        foreach (var result in (ToolResult[])[written, edited, moved, deleted])
        {
            result.Status.Should().Be(ToolStatus.Failed);
            result.Content.Should().StartWith("'src' is a directory. Only files can be ");
        }

        expectNoChange("return 10;");
    }

    [Fact]
    public async Task ACall_Should_BeAChange_When_TheUserChangedTheFileWhileItWaited()
    {
        approval.WhileWaiting = () => File.WriteAllText(PathOf(file), "return 30;");

        var actual = await edit(file, ("return 10;", "return 20;"));

        // The call changed nothing. The file is another one nevertheless, and what was built before is not what is there now.
        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Changes.Should().BeEmpty();
        session.ChangedPaths.Should().Equal(file);
        session.Build.Should().Be(VerificationState.NotRun);
    }

    private void expectNoChange(string content)
    {
        session.ChangedPaths.Should().BeEmpty();
        session.Build.Should().Be(VerificationState.Passed);
        approval.Requests.Should().BeEmpty();
        File.ReadAllText(PathOf(file)).Should().Be(content);
    }

    private Task<ToolResult> write(string path, string content) => execute(new WriteFileTool(PathPolicy, approval), new { path, content });

    private Task<ToolResult> edit(string path, params (string Old, string New)[] edits) =>
        execute(
            new EditFileTool(PathPolicy, approval),
            new { path, edits = edits.Select(change => new { old_text = change.Old, new_text = change.New }) });

    private Task<ToolResult> move(string source, string destination) => execute(new MoveFileTool(PathPolicy, approval), new { source, destination });

    private Task<ToolResult> delete(string path) => execute(new DeleteFileTool(PathPolicy, approval), new { path });

    private Task<ToolResult> execute(ITool tool, object arguments) =>
        new ChangeTrackingTool(tool, session, Root, changesOnlyFiles: true)
            .ExecuteAsync(CreateCall(tool.Definition.Name, JsonSerializer.Serialize(arguments)), TestContext.Current.CancellationToken);
}
