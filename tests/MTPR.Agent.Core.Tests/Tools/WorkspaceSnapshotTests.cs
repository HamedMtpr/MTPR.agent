using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class WorkspaceSnapshotTests : WorkspaceTestBase
{
    [Fact]
    public void Capture_Should_ReadAFile_ThatAnotherProgramHoldsOpenForWriting()
    {
        File.WriteAllText(PathOf("app.log"), "one");
        using var held = new FileStream(PathOf("app.log"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        var before = WorkspaceSnapshot.Capture(Root);

        held.Write("two"u8);
        held.Flush();
        var after = WorkspaceSnapshot.Capture(Root);

        before!.FindChanges(after!).Should().Equal("app.log");
    }

    [Fact]
    public void Capture_Should_LeaveOutTheStateOfAnEditor_ThatHoldsItsFilesForItself()
    {
        foreach (var file in (string[])[".vs/state.bin", ".idea/workspace.xml", "nested/.vs/state.bin", "src/A.cs"])
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file))!);
            File.WriteAllText(PathOf(file), "before");
        }

        using var held = new FileStream(PathOf(".vs/state.bin"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var before = WorkspaceSnapshot.Capture(Root);

        held.Write("after"u8);
        File.WriteAllText(PathOf(".idea/workspace.xml"), "after");
        File.WriteAllText(PathOf("nested/.vs/state.bin"), "after");
        File.WriteAllText(PathOf("src/A.cs"), "after");
        var after = WorkspaceSnapshot.Capture(Root);

        before!.FindChanges(after!).Should().Equal("src/A.cs");
    }

    [Fact]
    public void Capture_Should_KnowNothing_When_AFileOfTheWorkspaceCannotBeRead()
    {
        File.WriteAllText(PathOf("held.db"), "one");
        using var held = new FileStream(PathOf("held.db"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        WorkspaceSnapshot.Capture(Root).Should().BeNull();
    }
}
