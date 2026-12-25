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
    public async Task ExecuteAsync_Should_LeaveOutTheDirectoriesThatToolsWrite()
    {
        // The validation with a real model showed it: after a build, most hits of a search were generated files of the build output.
        string[] generated =
        [
            "src/App/obj/Debug/net10.0/App.AssemblyInfo.cs",
            "src/App/bin/Debug/net10.0/App.deps.json",
            "web/node_modules/package/index.js",
            ".vs/settings.json",
            ".idea/workspace.xml",
            "tests/App.Tests/OBJ/project.assets.json",
        ];

        foreach (var file in generated.Append("src/App/Rates.cs").Append("src/objects/Rate.cs"))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file))!);
            await File.WriteAllTextAsync(PathOf(file), "the rate", TestContext.Current.CancellationToken);
        }

        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "rate" }"""), TestContext.Current.CancellationToken);

        // A directory is left out by its whole name, in any case, wherever it lies.
        actual.Content.Should().Be("src/App/Rates.cs:1: the rate\nsrc/objects/Rate.cs:1: the rate");
        tool.Definition.Description.Should().Contain("bin, obj, node_modules and .git, are left out");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SearchTheFilesWhoseNamesStartWithADot_OnEverySystem()
    {
        // Outside of Windows such a name counts as hidden, and a search that skips hidden files finds no workflow and no editor setting there.
        Directory.CreateDirectory(PathOf(".github/workflows"));
        await File.WriteAllTextAsync(PathOf(".github/workflows/ci.yml"), "dotnet-version: 10.0.x", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf(".editorconfig"), "# the dotnet-version is set in the workflow", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "dotnet-version" }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().Be(".editorconfig:1: # the dotnet-version is set in the workflow\n.github/workflows/ci.yml:1: dotnet-version: 10.0.x");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SearchADirectoryThatToolsWrite_When_ItIsNamed()
    {
        Directory.CreateDirectory(PathOf("src/App/obj/Debug"));
        await File.WriteAllTextAsync(PathOf("src/App/obj/project.assets.json"), "the rate", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("src/App/obj/Debug/App.AssemblyInfo.cs"), "the rate", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "rate", "path": "src/App/obj" }"""), TestContext.Current.CancellationToken);

        // A hit names its file by its path in the workspace, which is what the other tools take, wherever the search started.
        actual.Content.Should().Be("src/App/obj/Debug/App.AssemblyInfo.cs:1: the rate\nsrc/App/obj/project.assets.json:1: the rate");
        tool.Definition.Description.Should().Contain("with paths relative to the workspace");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SearchOneFile_When_ThePathNamesAFile()
    {
        // A run with a real model showed it: the model asked for the lines of one file and was told that a directory was not found.
        Directory.CreateDirectory(PathOf("src/Paging"));
        await File.WriteAllTextAsync(PathOf("src/Paging/Pager.cs"), "class Pager\n{\n    int PageCount;\n}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("src/Paging/Other.cs"), "int PageCount;", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "pagecount", "path": "src/Paging/Pager.cs" }"""), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "src/Paging/Pager.cs:3: int PageCount;"));
        tool.Definition.Description.Should().StartWith("Searches the text files of a directory, or one file, ");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotSearchANamedFile_ThatItMayNotRead()
    {
        Directory.CreateDirectory(PathOf("config"));
        await File.WriteAllTextAsync(PathOf("config/secrets.json"), """{ "token": "needle" }""", TestContext.Current.CancellationToken);
        var tool = new SearchFilesTool(PathPolicy, file => Path.GetFileName(file) != "secrets.json");

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "needle", "path": "config/secrets.json" }"""), TestContext.Current.CancellationToken);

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
    public async Task ExecuteAsync_Should_NameTheFilesByTheirOwnPlace_When_TheSearchStartsAtALink()
    {
        // The permissions are asked about every file that a search reads, and their rules know a file by its place and not by the name of a link.
        List<string> asked = [];
        var link = PathOf("alias");
        Directory.CreateDirectory(PathOf("secrets"));
        await File.WriteAllTextAsync(PathOf("secrets/key.txt"), "a needle", TestContext.Current.CancellationToken);
        await DirectoryLink.CreateAsync(link, PathOf("secrets"), TestContext.Current.CancellationToken);

        try
        {
            var tool = new SearchFilesTool(PathPolicy, file =>
            {
                asked.Add(Path.GetRelativePath(Root, file).Replace('\\', '/'));

                return true;
            });

            var actual = await tool.ExecuteAsync(
                CreateCall("search_files", """{ "query": "needle", "path": "alias" }"""),
                TestContext.Current.CancellationToken);

            actual.Content.Should().Be("secrets/key.txt:1: a needle");
            asked.Should().Equal("secrets/key.txt");
        }
        finally
        {
            DirectoryLink.Delete(link);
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
    public async Task ExecuteAsync_Should_NameAMissingPath_AsTheModelNamedIt()
    {
        var tool = new SearchFilesTool(PathPolicy);

        var actual = await tool.ExecuteAsync(CreateCall("search_files", """{ "query": "x", "path": "none" }"""), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The path 'none' does not exist."));
    }
}
