using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;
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
    public void ChangeTypeOf_Should_TellWhatHappenedToAFile()
    {
        File.WriteAllText(PathOf("modified.txt"), "before");
        File.WriteAllText(PathOf("deleted.txt"), "before");
        var before = WorkspaceSnapshot.Capture(Root)!;

        File.WriteAllText(PathOf("modified.txt"), "after");
        File.Delete(PathOf("deleted.txt"));
        File.WriteAllText(PathOf("added.txt"), "after");
        var after = WorkspaceSnapshot.Capture(Root)!;

        before.FindChanges(after).Order(StringComparer.Ordinal).Select(path => (path, before.ChangeTypeOf(path, after))).Should().Equal(
            ("added.txt", FileChangeType.Added),
            ("deleted.txt", FileChangeType.Deleted),
            ("modified.txt", FileChangeType.Modified));
    }

    [Fact]
    public void IdentityOf_Should_TellTheContentOfAFile_AndThatThereIsNone()
    {
        Directory.CreateDirectory(PathOf("src"));
        File.WriteAllText(PathOf("src/A.cs"), "before");
        var before = WorkspaceSnapshot.Capture(Root)!;

        File.WriteAllText(PathOf("src/A.cs"), "after");

        // The snapshot keeps the moment, and it says the same as whoever reads the file alone.
        before.IdentityOf("src/A.cs").Should().NotBe(ContentIdentity.OfWhole(PathOf("src/A.cs")));
        WorkspaceSnapshot.Capture(Root)!.IdentityOf("src/A.cs").Should().Be(ContentIdentity.OfWhole(PathOf("src/A.cs")));
        before.IdentityOf("src/B.cs").Should().Be(ContentIdentity.Missing);
    }

    [Fact]
    public void Capture_Should_KnowNothing_When_AFileOfTheWorkspaceCannotBeRead()
    {
        File.WriteAllText(PathOf("held.db"), "one");
        using var held = new FileStream(PathOf("held.db"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        WorkspaceSnapshot.Capture(Root).Should().BeNull();
    }
}
