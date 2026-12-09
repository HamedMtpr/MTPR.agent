using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class SearchFilesToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ReturnMatchingLines_IgnoringCase()
    {
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllTextAsync(PathOf("src/a.txt"), "one\n  Needle here\nthree", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle" }"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("src/a.txt:2: Needle here");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnNoMatches_When_NothingFound()
    {
        await File.WriteAllTextAsync(PathOf("a.txt"), "abc", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "zzz" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().Be("No matches.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SkipGitDirectoryAndBinaryFiles()
    {
        Directory.CreateDirectory(PathOf(".git"));
        await File.WriteAllTextAsync(PathOf(".git/config"), "needle", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("bin.dat"), "needle\0", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().Be("No matches.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_TruncateResults_When_LimitIsExceeded()
    {
        await File.WriteAllLinesAsync(PathOf("a.txt"), Enumerable.Repeat("needle", 101), TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().EndWith("(results truncated)");
        actual.Content.Split('\n').Should().HaveCount(101);
    }

    [Fact]
    public async Task ExecuteAsync_Should_SkipTheFilesThatItMayNotRead()
    {
        Directory.CreateDirectory(PathOf("config"));
        await File.WriteAllTextAsync(PathOf("config/secrets.json"), """{ "token": "needle" }""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("a.txt"), "a needle", TestContext.Current.CancellationToken);
        List<string> asked = [];
        var tool = new SearchFilesTool(PathPolicy, file =>
        {
            asked.Add(Path.GetFileName(file));

            return Path.GetFileName(file) != "secrets.json";
        });

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().Be("a.txt:1: a needle");
        asked.Should().BeEquivalentTo("secrets.json", "a.txt");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotFollowALink()
    {
        // The link leads to a directory outside the workspace, and another one to a directory inside of it.
        var workspace = Directory.CreateDirectory(PathOf("workspace")).FullName;
        var outside = Directory.CreateDirectory(PathOf("outside")).FullName;
        Directory.CreateDirectory(Path.Combine(workspace, "src"));
        await File.WriteAllTextAsync(Path.Combine(outside, "secret.txt"), "needle outside", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(workspace, "src", "a.txt"), "needle inside", TestContext.Current.CancellationToken);
        var leaving = Path.Combine(workspace, "shared");
        var staying = Path.Combine(workspace, "alias");
        await DirectoryLink.CreateAsync(leaving, outside, TestContext.Current.CancellationToken);
        await DirectoryLink.CreateAsync(staying, Path.Combine(workspace, "src"), TestContext.Current.CancellationToken);

        try
        {
            var tool = new SearchFilesTool(new WorkspacePathPolicy(workspace));

            var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle" }"""), TestContext.Current.CancellationToken);

            // What a link names inside the workspace is found once, at its own place.
            actual.Content.Should().Be("src/a.txt:1: needle inside");
        }
        finally
        {
            Directory.Delete(leaving);
            Directory.Delete(staying);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotReadALinkToAFile()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a link to a file needs a privilege on Windows.");

        var workspace = Directory.CreateDirectory(PathOf("workspace")).FullName;
        var outside = Directory.CreateDirectory(PathOf("outside")).FullName;
        await File.WriteAllTextAsync(Path.Combine(outside, "secret.txt"), "needle outside", TestContext.Current.CancellationToken);
        File.CreateSymbolicLink(Path.Combine(workspace, "notes.txt"), Path.Combine(outside, "secret.txt"));
        var tool = new SearchFilesTool(new WorkspacePathPolicy(workspace));

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().Be("No matches.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_DirectoryIsMissing()
    {
        var tool = new SearchFilesTool(PathPolicy);

        var act = () => tool.ExecuteAsync(CreateCall("search_files", """{ "query": "x", "path": "none" }"""), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<DirectoryNotFoundException>();
    }
}
