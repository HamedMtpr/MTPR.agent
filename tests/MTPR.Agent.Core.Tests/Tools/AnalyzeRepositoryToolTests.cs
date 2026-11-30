using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class AnalyzeRepositoryToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ReturnJson_When_DirectoryExists()
    {
        File.WriteAllText(PathOf("A.csproj"), "<Project />");

        var actual = await CreateTool().ExecuteAsync(
            CreateCall("analyze_repository", "{}"),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("\"projects\"").And.Contain("A.csproj");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_DirectoryIsMissing()
    {
        var act = () => CreateTool().ExecuteAsync(
            CreateCall("analyze_repository", """{ "path": "missing" }"""),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<DirectoryNotFoundException>();
    }

    private AnalyzeRepositoryTool CreateTool() =>
        new(
            PathPolicy,
            new RepositoryAnalyzer(
                new RepositoryScanner(),
                new SolutionParser(),
                new ProjectParser(),
                new SourceTreeAnalyzer(),
                new GitAnalyzer(new StubCommandRunner(exitCode: 1)),
                new RoslynCodeAnalyzer(),
                new RepositoryAnalysisOptions()));
}
