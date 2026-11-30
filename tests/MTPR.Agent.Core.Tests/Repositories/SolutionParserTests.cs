using MTPR.Agent.Core.Parsers;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class SolutionParserTests : RepositoryTestBase
{
    [Fact]
    public async Task ParseAsync_Should_ReadProjects_When_SolutionIsSlnx()
    {
        WriteFile(
            "App.slnx",
            """
            <Solution>
              <Folder Name="/docs/"><File Path="README.md" /></Folder>
              <Project Path="src/B/B.csproj" />
              <Project Path="src/A/A.csproj" />
            </Solution>
            """);

        var actual = await new SolutionParser().ParseAsync(Root, "App.slnx", TestContext.Current.CancellationToken);

        actual.Path.Should().Be("App.slnx");
        actual.Projects.Should().Equal("src/A/A.csproj", "src/B/B.csproj");
    }

    [Fact]
    public async Task ParseAsync_Should_ReadProjects_When_SolutionIsSln()
    {
        WriteFile(
            "sln/App.sln",
            """
            Microsoft Visual Studio Solution File, Format Version 12.00
            Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "A", "..\src\A\A.csproj", "{1}"
            EndProject
            Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "docs", "docs", "{2}"
            EndProject
            """);

        var actual = await new SolutionParser().ParseAsync(
            Root,
            "sln/App.sln",
            TestContext.Current.CancellationToken);

        actual.Projects.Should().Equal("src/A/A.csproj");
    }
}
