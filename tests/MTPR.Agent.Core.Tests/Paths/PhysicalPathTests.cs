using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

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

    private static Task linkAsync(string link, string target) =>
        DirectoryLink.CreateAsync(link, target, TestContext.Current.CancellationToken);
}
