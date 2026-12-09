using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class RepositoryScannerTests : RepositoryTestBase
{
    [Fact]
    public void Scan_Should_SkipIgnoredDirectories_And_ReturnRelativePaths()
    {
        WriteFile("a.txt", "");
        WriteFile("src/b.cs", "");
        WriteFile("src/bin/c.dll", "");
        WriteFile("obj/d.cs", "");
        WriteFile(".git/config", "");

        var actual = new RepositoryScanner().Scan(Root);

        actual.Should().Equal("a.txt", "src/b.cs");
    }

    [Fact]
    public async Task Scan_Should_NotFollowALink()
    {
        // One link leads to a directory outside the workspace, and another one to a directory inside of it.
        WriteFile("outside/Secret.csproj", "<Project />");
        WriteFile("workspace/src/App.csproj", "<Project />");
        var workspace = PathOf("workspace");
        var leaving = Path.Combine(workspace, "shared");
        var staying = Path.Combine(workspace, "alias");
        await DirectoryLink.CreateAsync(leaving, PathOf("outside"), TestContext.Current.CancellationToken);
        await DirectoryLink.CreateAsync(staying, Path.Combine(workspace, "src"), TestContext.Current.CancellationToken);

        try
        {
            var actual = new RepositoryScanner().Scan(workspace);

            // What a link names inside the workspace is listed once, at its own place.
            actual.Should().Equal("src/App.csproj");
        }
        finally
        {
            Directory.Delete(leaving);
            Directory.Delete(staying);
        }
    }

    [Fact]
    public void Scan_Should_NotListALinkToAFile()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a link to a file needs a privilege on Windows.");

        WriteFile("outside/Secret.csproj", "<Project />");
        WriteFile("workspace/App.csproj", "<Project />");
        File.CreateSymbolicLink(PathOf("workspace/Linked.csproj"), PathOf("outside/Secret.csproj"));

        var actual = new RepositoryScanner().Scan(PathOf("workspace"));

        actual.Should().Equal("App.csproj");
    }
}
