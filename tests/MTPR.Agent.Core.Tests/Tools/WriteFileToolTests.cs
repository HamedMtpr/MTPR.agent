using System.Text;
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
    public async Task ExecuteAsync_Should_NotWrite_When_Denied()
    {
        var tool = new WriteFileTool(PathPolicy, new StubApprovalService(approved: false));

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Denied);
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
    public async Task ExecuteAsync_Should_ReplaceAFile_When_ItIsNoUtf8Text()
    {
        await write([0xFF, 0xFE, 0x41, 0x00]);
        var tool = new WriteFileTool(PathPolicy, new StubApprovalService(approved: true));

        var actual = await tool.ExecuteAsync(CreateCall("write_file", arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        (await read()).Should().Equal([.. "data"u8]);
    }

    private Task<byte[]> read() => File.ReadAllBytesAsync(PathOf("sub/b.txt"), TestContext.Current.CancellationToken);

    private Task write(byte[] content)
    {
        Directory.CreateDirectory(PathOf("sub"));

        return File.WriteAllBytesAsync(PathOf("sub/b.txt"), content, TestContext.Current.CancellationToken);
    }
}
