using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Runners;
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

    private async Task linkAsync(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            var junction = await new ProcessCommandRunner().RunAsync("cmd.exe", ["/c", "mklink", "/J", link, target], Root, TestContext.Current.CancellationToken);

            junction.ExitCode.Should().Be(0, junction.Output);
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }
    }
}
