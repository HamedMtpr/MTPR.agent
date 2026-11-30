using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class RepositoryAnalyzerTests : RepositoryTestBase
{
    [Fact]
    public async Task AnalyzeAsync_Should_CombineAllAnalyses()
    {
        WriteFile("App.slnx", """<Solution><Project Path="src/A.csproj" /></Solution>""");
        WriteFile("src/A.csproj", "<Project />");
        WriteFile("src/One.cs", "class One { }");
        WriteFile("src/Two.cs", "class Two { }");

        var actual = await CreateAnalyzer(maxSourceFiles: 1).AnalyzeAsync(Root, TestContext.Current.CancellationToken);

        actual.Solutions.Single().Projects.Should().Equal("src/A.csproj");
        actual.Projects.Single().Name.Should().Be("A");
        actual.SourceTree.TotalFiles.Should().Be(4);
        actual.Git.IsRepository.Should().BeTrue();
        actual.SourceFiles.Should().ContainSingle();
    }

    private static RepositoryAnalyzer CreateAnalyzer(int maxSourceFiles) =>
        new(
            new RepositoryScanner(),
            new SolutionParser(),
            new ProjectParser(),
            new SourceTreeAnalyzer(),
            new GitAnalyzer(new StubCommandRunner(output: "x")),
            new RoslynCodeAnalyzer(),
            new RepositoryAnalysisOptions(maxSourceFiles));
}
