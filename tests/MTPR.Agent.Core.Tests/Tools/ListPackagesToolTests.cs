using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class ListPackagesToolTests : RepositoryTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ListEveryPackageWithItsVersionsAndTheFilesThatDefineThem()
    {
        WriteFile("Directory.Packages.props", project("""<PackageVersion Include="Serilog" Version="3.1.1" />"""));
        WriteFile(
            "src/App/App.csproj",
            project(
                """<PackageReference Include="Serilog" />""",
                """<PackageReference Include="polly" Version="8.2.0" />""",
                """<PackageReference Include="polly" Version="8.2.0" Condition="'$(A)' == ''" />"""));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" />""", """<PackageReference Include="Polly" Version="7.0.0" />"""));
        WriteFile("tests/Lib.Tests/Lib.Tests.csproj", project("""<PackageReference Include="xunit.v3" Version="$(XunitVersion)" />"""));
        WriteFile("src/App/obj/App.csproj.nuget.g.props", project("""<PackageReference Include="Generated" Version="1.0.0" />"""));
        WriteFile("src/App/Program.cs", "class Program { }");

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Should().Be(
            """
            polly
                8.2.0 in src/App/App.csproj
                7.0.0 in src/Lib/Lib.csproj
            Serilog
                3.1.1 in Directory.Packages.props (PackageVersion)
                referenced without a version in src/App/App.csproj, src/Lib/Lib.csproj
            xunit.v3
                $(XunitVersion) in tests/Lib.Tests/Lib.Tests.csproj
            """.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("src/App/App.csproj", "Polly")]
    [InlineData("src/App/", "Polly")]
    [InlineData("src", "Polly", "Serilog")]
    [InlineData("src/Ap", "No package references found.")]
    public async Task ExecuteAsync_Should_ListOnlyThePackagesBelowThePath(string path, params string[] expected)
    {
        WriteFile("Directory.Packages.props", project("""<PackageVersion Include="Central" Version="1.0.0" />"""));
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Polly" Version="8.2.0" />"""));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute(JsonSerializer.Serialize(new { path }));

        actual.Content.ReplaceLineEndings("\n").Split('\n').Where(line => !line.StartsWith(' ')).Should().Equal(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FollowTheFileSystem_When_ThePathIsWrittenInAnotherCase()
    {
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Polly" Version="8.2.0" />"""));

        var actual = await execute("""{ "path": "SRC/app" }""");

        actual.Content.Should().StartWith(Directory.Exists(PathOf("SRC/app")) ? "Polly" : "No package references found.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NameTheFilesThatCannotBeRead()
    {
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Polly" Version="8.2.0" />"""));
        WriteFile("src/Broken/Broken.csproj", "<Project><ItemGroup></Project>");
        WriteFile("src/Large/Large.props", $"<Project>{new string(' ', 1024 * 1024)}</Project>");
        File.WriteAllBytes(PathOf(Path.Combine("src", "Binary.targets")), [0x3C, 0xFF, 0xFE, 0x3E]);
        var scanner = new StubRepositoryScanner(
            "src/App/App.csproj",
            "src/Binary.targets",
            "src/Broken/Broken.csproj",
            "src/Gone/Gone.csproj",
            "src/Large/Large.props");

        var actual = await new ListPackagesTool(scanner, PathPolicy, Root)
            .ExecuteAsync(CreateCall("list_packages", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Should().Be(
            """
            Polly
                8.2.0 in src/App/App.csproj
            (4 file(s) could not be read: src/Binary.targets, src/Broken/Broken.csproj, src/Gone/Gone.csproj, src/Large/Large.props.)
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheFirstPackagesAndCountTheRest_When_ThereAreTooMany()
    {
        WriteFile(
            "App.csproj",
            project([.. Enumerable.Range(1, 203).Select(index => $"""<PackageReference Include="Package{index:000}" Version="1.0.0" />""")]));

        var actual = await execute("{}");

        actual.Content.ReplaceLineEndings("\n").Split('\n').Count(line => line.StartsWith("Package", StringComparison.Ordinal)).Should().Be(200);
        actual.Content.Should().EndWith("(3 more packages; narrow the path.)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatNothingWasFound_When_NoFileReferencesAPackage()
    {
        WriteFile("App.csproj", project());

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("No package references found.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Stop_When_Cancelled()
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Polly" Version="8.2.0" />"""));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => new ListPackagesTool(new RepositoryScanner(), PathPolicy, Root).ExecuteAsync(CreateCall("list_packages", "{}"), cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var act = () => execute("""{ "path": "../elsewhere" }""");

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Fact]
    public void Definition_Should_NameTheTool()
    {
        new ListPackagesTool(new RepositoryScanner(), PathPolicy, Root).Definition.Name.Should().Be("list_packages");
    }

    private Task<ToolResult> execute(string arguments) =>
        new ListPackagesTool(new RepositoryScanner(), PathPolicy, Root)
            .ExecuteAsync(CreateCall("list_packages", arguments), TestContext.Current.CancellationToken);

    private static string project(params string[] items) =>
        $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n{string.Concat(items.Select(item => $"    {item}\n"))}  </ItemGroup>\n</Project>\n";
}
