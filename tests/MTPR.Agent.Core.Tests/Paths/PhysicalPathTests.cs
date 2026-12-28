using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Paths;

public sealed class PhysicalPathTests : WorkspaceTestBase
{
    [Fact]
    public async Task Resolve_Should_ReplaceALinkOnTheWay_ByItsTarget()
    {
        var target = PathOf("target");
        var link = PathOf("link");
        Directory.CreateDirectory(Path.Combine(target, "nested"));
        await linkAsync(link, target);

        try
        {
            var actual = PhysicalPath.Resolve(Path.Combine(link, "nested"));

            actual.Should().Be(Path.Combine(PhysicalPath.Resolve(target), "nested"));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task Resolve_Should_ResolveTheLinksInTheTargetOfALink()
    {
        // The second link is written through the first one, as a link below /var is on macOS, where /var is a link itself.
        var target = PathOf("target");
        var first = PathOf("first");
        var second = PathOf("second");
        Directory.CreateDirectory(Path.Combine(target, "inner"));
        await linkAsync(first, target);
        await linkAsync(second, Path.Combine(first, "inner"));

        try
        {
            var actual = PhysicalPath.Resolve(Path.Combine(second, "deeper"));

            actual.Should().Be(Path.Combine(PhysicalPath.Resolve(target), "inner", "deeper"));
        }
        finally
        {
            Directory.Delete(second);
            Directory.Delete(first);
        }
    }

    [Fact]
    public void Resolve_Should_KeepTheSegmentsThatDoNotExist()
    {
        var physicalRoot = PhysicalPath.Resolve(Root);

        var actual = PhysicalPath.Resolve(Path.Combine(Root, "missing", "deeper"));

        actual.Should().Be(Path.Combine(physicalRoot, "missing", "deeper"));
    }

    [Fact]
    public void Resolve_Should_ReplaceALinkToAFile_ByItsTarget()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a link to a file needs a privilege on Windows.");

        var target = PathOf("target.txt");
        var link = PathOf("link.txt");
        File.WriteAllText(target, "content");
        File.CreateSymbolicLink(link, target);

        var actual = PhysicalPath.Resolve(link);

        actual.Should().Be(Path.Combine(PhysicalPath.Resolve(Root), "target.txt"));
    }

    [Fact]
    public void Resolve_Should_ReplaceALinkWhoseTargetDoesNotExist_ByItsTarget()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a link to a file needs a privilege on Windows.");

        var link = PathOf("link.txt");
        File.CreateSymbolicLink(link, PathOf("missing.txt"));

        var actual = PhysicalPath.Resolve(link);

        actual.Should().Be(Path.Combine(PhysicalPath.Resolve(Root), "missing.txt"));
    }

    [Fact]
    public async Task Resolve_Should_StayOnTheShare_BehindALink()
    {
        var share = TestDirectory.OnShare(Root);
        Directory.CreateDirectory(PathOf("target"));
        await linkAsync(PathOf("link"), PathOf("target"));

        var actual = PhysicalPath.Resolve(Path.Combine(share, "link", "nested"));

        actual.Should().Be(Path.Combine(PhysicalPath.Resolve(Path.Combine(share, "target")), "nested"));
    }

    [Fact]
    public void Resolve_Should_FindTheFileThatTheSystemReads_When_ALinkStepsBackBehindAnotherLink()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a symbolic link needs a privilege on Windows.");

        // Whoever takes 'dir/..' for the directory of the link looks for the file in 'project', where it does not exist.
        Directory.CreateDirectory(PathOf("project"));
        Directory.CreateDirectory(PathOf("shared/deep"));
        File.WriteAllText(PathOf("shared/notes.txt"), "content");
        Directory.CreateSymbolicLink(PathOf("project/dir"), "../shared/deep");
        File.CreateSymbolicLink(PathOf("shared/deep/next.txt"), "../notes.txt");
        File.CreateSymbolicLink(PathOf("project/direct.txt"), "dir/../notes.txt");
        File.CreateSymbolicLink(PathOf("project/chained.txt"), "./dir/next.txt");

        foreach (var link in (string[])[PathOf("project/direct.txt"), PathOf("project/chained.txt")])
        {
            File.ReadAllText(link).Should().Be("content", link);
            PhysicalPath.Resolve(link).Should().Be(Path.Combine(PhysicalPath.Resolve(Root), "shared", "notes.txt"), link);
        }
    }

    [Fact]
    public async Task Resolve_Should_Throw_When_TheLinksLeadInACircle_OnWhichThePathGrows()
    {
        // No link names another one: each leads to a directory below the other, so the path gets longer with every step.
        var first = PathOf("first");
        var second = PathOf("second");
        await linkAsync(first, Path.Combine(second, "one"));
        await linkAsync(second, Path.Combine(first, "two"));

        try
        {
            var act = () => PhysicalPath.Resolve(first);

            act.Should().Throw<IOException>();
        }
        finally
        {
            DirectoryLink.Delete(first);
            DirectoryLink.Delete(second);
        }
    }

    [Fact]
    public void Resolve_Should_FollowAsManyLinksAsWindows_AndNoMore()
    {
        // The link leads back to the directory that holds it, so every time that the path names it one more link is followed.
        Dictionary<string, string> links = new() { [at("work", "again")] = at("work") };

        PhysicalPath.Resolve(through(63), links.GetValueOrDefault).Should().Be(at("work"));

        var act = () => PhysicalPath.Resolve(through(64), links.GetValueOrDefault);

        act.Should().Throw<IOException>().WithMessage($"The links behind '{at("work", "again")}' lead in a circle, or there are more than 63 of them.");

        static string through(int times) => at(["work", .. Enumerable.Repeat("again", times)]);
    }

    [Fact]
    public void Resolve_Should_StepBackFromThePlaceBehindALink()
    {
        Dictionary<string, string> links = new()
        {
            [at("project", "dir")] = at("shared", "deep"),
            [at("project", "direct.txt")] = at("project", "dir", "..", "notes.txt"),
            [at("project", "chained.txt")] = at("project", ".", "dir", "next.txt"),
            [at("shared", "deep", "next.txt")] = at("shared", "deep", "..", "notes.txt"),
        };

        foreach (var name in (string[])["direct.txt", "chained.txt"])
        {
            PhysicalPath.Resolve(at("project", name), links.GetValueOrDefault).Should().Be(at("shared", "notes.txt"), name);
            PhysicalPath.IsInside(at("project"), at("project", name), links.GetValueOrDefault).Should().BeFalse(name);
            PhysicalPath.IsInside(at("shared"), at("project", name), links.GetValueOrDefault).Should().BeTrue(name);
        }
    }

    [Fact]
    public void Link_Should_StayInThePath_LikeADriveOfItsOwn_When_ItsPlaceHasNoOtherName()
    {
        // So answers Windows for a link on a share that leads out of the share, and for a directory that shows a drive without a letter.
        Dictionary<string, string> links = new()
        {
            [at("project", "drive")] = at("project", "drive"),
            [at("project", "alias")] = at("project", "drive", "src"),
            [at("project", "drive", "inner")] = at("project", "drive", "inner"),
            [at("project", "drive", "src", "back")] = at("project", "drive"),
        };

        // By its text the link lies in the project, and what it names lies on another drive.
        PhysicalPath.Resolve(at("project", "alias", "App.cs"), links.GetValueOrDefault).Should().Be(at("project", "drive", "src", "App.cs"));
        isInside(at("project"), at("project", "drive")).Should().BeFalse();
        isInside(at("project"), at("project", "drive", "src")).Should().BeFalse();
        isInside(at("project"), at("project", "alias")).Should().BeFalse();
        isInside(at("project"), at("project", "src")).Should().BeTrue();

        // A workspace on that drive holds what lies on the drive, and not what a second link of this kind leads to.
        isInside(at("project", "drive"), at("project", "drive")).Should().BeTrue();
        isInside(at("project", "drive"), at("project", "drive", "src", "back", "App.cs")).Should().BeTrue();
        isInside(at("project", "alias"), at("project", "drive", "src", "App.cs")).Should().BeTrue();
        isInside(at("project", "drive"), at("project", "drive", "inner")).Should().BeFalse();
        isInside(at("project", "drive"), at("project")).Should().BeFalse();

        bool isInside(string directory, string path) => PhysicalPath.IsInside(directory, path, links.GetValueOrDefault);
    }

    [Theory]
    [InlineData(@"UNC\server\share", @"\\server\share")]
    [InlineData(@"UNC\server\share\project\src", @"\\server\share\project\src")]
    [InlineData(@"\\server\share\project", @"\\server\share\project")]
    [InlineData(@"C:\UNC\project", @"C:\UNC\project")]
    public void Restored_Should_CompleteTheNameOfAPlaceOnAShare_AndNoOtherName(string name, string expected)
    {
        PhysicalPath.Restored(name).Should().Be(expected);
    }

    private static string at(params string[] names) => Path.Combine([Path.GetPathRoot(Path.GetTempPath())!, .. names]);

    private static Task linkAsync(string link, string target) =>
        DirectoryLink.CreateAsync(link, target, TestContext.Current.CancellationToken);
}
