using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class GetDependencyGraphToolTests : WorkspaceTestBase
{
    private static readonly DependencyGraph graph = new(
        [
            KnowledgeTestData.Project("src/Core/Core.csproj", packages: ["Roslyn"]),
            KnowledgeTestData.Project("src/App/App.csproj", outputType: "Exe", layer: 1, dependencies: ["src/Core/Core.csproj"])
        ],
        ["src/Core/Core.csproj", "src/Core/Core.csproj"]);

    [Fact]
    public async Task ExecuteAsync_Should_ReturnTheWholeGraphAsJson_When_NoProjectIsGiven()
    {
        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);

        using var document = JsonDocument.Parse(actual.Content);
        var projects = document.RootElement.GetProperty("projects");

        projects.GetArrayLength().Should().Be(2);
        projects[1].GetProperty("name").GetString().Should().Be("App");
        projects[1].GetProperty("layer").GetInt32().Should().Be(1);
        projects[1].GetProperty("dependencies")[0].GetString().Should().Be("src/Core/Core.csproj");
        projects[0].GetProperty("packages")[0].GetString().Should().Be("Roslyn");
        projects[0].GetProperty("isTestProject").GetBoolean().Should().BeFalse();
        document.RootElement.GetProperty("cycle").GetArrayLength().Should().Be(2);
    }

    [Theory]
    [InlineData("App")]
    [InlineData("app")]
    [InlineData("src/App/App.csproj")]
    [InlineData("src\\\\App\\\\app.csproj")]
    public async Task ExecuteAsync_Should_ReturnOneProject_When_ItsNameOrPathIsGiven(string project)
    {
        var actual = await execute($"{{ \"project\": \"{project}\" }}");

        actual.Status.Should().Be(ToolStatus.Succeeded);

        using var document = JsonDocument.Parse(actual.Content);

        document.RootElement.GetProperty("path").GetString().Should().Be("src/App/App.csproj");
        document.RootElement.GetProperty("outputType").GetString().Should().Be("Exe");
        document.RootElement.TryGetProperty("projects", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("App", "src/App/App.csproj")]
    [InlineData("app", "src/app/app.csproj")]
    [InlineData("src/app/app.csproj", "src/app/app.csproj")]
    [InlineData("APP", "src/App/App.csproj")]
    public async Task ExecuteAsync_Should_PreferTheProjectThatIsWrittenLikeThis_When_AnotherOneDiffersOnlyInCase(string project, string expected)
    {
        var twins = new DependencyGraph([KnowledgeTestData.Project("src/App/App.csproj"), KnowledgeTestData.Project("src/app/app.csproj")], []);

        var actual = await new GetDependencyGraphTool(new StubDependencyGraphAnalyzer(twins))
            .ExecuteAsync(CreateCall("get_dependency_graph", $"{{ \"project\": \"{project}\" }}"), TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(actual.Content);

        document.RootElement.GetProperty("path").GetString().Should().Be(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_AndNameTheKnownProjects_When_ProjectIsUnknown()
    {
        var actual = await execute("""{ "project": "Web" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("Project 'Web' was not found. Known projects: Core, App");
    }

    [Fact]
    public void Definition_Should_NameTheTool()
    {
        new GetDependencyGraphTool(new StubDependencyGraphAnalyzer(graph)).Definition.Name.Should().Be("get_dependency_graph");
    }

    private static Task<ToolResult> execute(string arguments) =>
        new GetDependencyGraphTool(new StubDependencyGraphAnalyzer(graph))
            .ExecuteAsync(CreateCall("get_dependency_graph", arguments), TestContext.Current.CancellationToken);
}
