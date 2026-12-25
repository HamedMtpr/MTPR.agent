using System.Text;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class FileChangesTests : WorkspaceTestBase
{
    [Fact]
    public void Added_Should_ShowTheWholeText()
    {
        FileChanges.Added("src/A.cs", "a\n").Should().Be(new FileChange("src/A.cs", FileChangeType.Added, 1, 0, "@@ -0,0 +1,1 @@\n+a"));
    }

    [Fact]
    public void Modified_Should_ShowTheDifference()
    {
        FileChanges.Modified("src/A.cs", "a\n", "b\nc\n").Should().Be(
            new FileChange("src/A.cs", FileChangeType.Modified, 2, 1, "@@ -1,1 +1,2 @@\n-a\n+b\n+c"));
    }

    [Fact]
    public void Deleted_Should_ShowWhatIsLost()
    {
        FileChanges.Deleted("src/A.cs", "a\n").Should().Be(new FileChange("src/A.cs", FileChangeType.Deleted, 0, 1, "@@ -1,1 +0,0 @@\n-a"));
    }

    [Fact]
    public void Moved_Should_NameBothPaths_AndChangeNoLine()
    {
        FileChanges.Moved("src\\A.cs", "./src/Orders/A.cs").Should().Be(
            new FileChange("src/Orders/A.cs", FileChangeType.Renamed, 0, 0, string.Empty) { OldPath = "src/A.cs" });
    }

    [Fact]
    public void Changes_Should_SayThatTheDifferenceIsNotShown_When_ATextIsBinaryOrTooLarge()
    {
        var large = new string('x', 1_000_001);

        FileChanges.Modified("a.bin", null, "text").Should().Be(new FileChange("a.bin", FileChangeType.Modified, 0, 0, null));
        FileChanges.Deleted("a.bin", "bin\0ary").Difference.Should().BeNull();
        FileChanges.Added("a.txt", large).Difference.Should().BeNull();
        FileChanges.Modified("a.txt", large, "text").Difference.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_Should_GiveTheTextWithoutItsByteOrderMark()
    {
        await File.WriteAllTextAsync(PathOf("a.txt"), "سلام\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), TestContext.Current.CancellationToken);

        var actual = await FileChanges.ReadAsync(PathOf("a.txt"), TestContext.Current.CancellationToken);

        actual!.Text.Should().Be("سلام\n");
    }

    [Fact]
    public async Task ReadAsync_Should_GiveNothing_When_TheFileCannotBeShown()
    {
        await File.WriteAllBytesAsync(PathOf("a.bin"), [0xFF, 0xFE, 0x00], TestContext.Current.CancellationToken);

        await using (var large = File.Create(PathOf("large.txt")))
        {
            large.SetLength((4 * 1024 * 1024) + 1);
        }

        (await FileChanges.ReadAsync(PathOf("a.bin"), TestContext.Current.CancellationToken)).Should().BeNull();
        (await FileChanges.ReadAsync(PathOf("large.txt"), TestContext.Current.CancellationToken)).Should().BeNull();
    }

    [Fact]
    public void Outdated_Should_TellTheModelToReadTheFileAgain()
    {
        var call = CreateCall("write_file", "{}");

        FileChanges.Outdated(call, "src/A.cs").Should().Be(new ToolResult(
            "call-1",
            ToolStatus.Failed,
            "'src/A.cs' changed while the call waited for approval, so the call changed nothing."
            + " Read the file again and repeat the change with its present content."));
    }
}
