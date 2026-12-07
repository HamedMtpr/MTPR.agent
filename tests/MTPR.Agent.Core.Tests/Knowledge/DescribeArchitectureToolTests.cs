using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class DescribeArchitectureToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_DescribeProjectsAndNamespacesWithTheirImports()
    {
        var overview = new ArchitectureOverview(
            [new("Core", "src/Core/Core.csproj", "library", [], 0, [], [])],
            [new("Shop", 2, ["Core"], ["Shop.Money"], false), new("Shop.Tests", 1, ["Core.Tests"], [], true)],
            []);
        var tool = new DescribeArchitectureTool(new StubArchitectureAnalyzer(overview));

        var actual = await tool.ExecuteAsync(CreateCall("describe_architecture", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "Projects, dependencies first:",
            "- Core (library) at src/Core/Core.csproj",
            "Namespaces:",
            "- Shop: 2 types in Core; uses Shop.Money",
            "- Shop.Tests: 1 types in Core.Tests");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatNothingWasFound_When_WorkspaceIsEmpty()
    {
        var tool = new DescribeArchitectureTool(new StubArchitectureAnalyzer(new ArchitectureOverview([], [], [])));

        var actual = await tool.ExecuteAsync(CreateCall("describe_architecture", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("No projects and no C# types were found.");
    }

    [Fact]
    public void Definition_Should_NameTheTool()
    {
        new DescribeArchitectureTool(new StubArchitectureAnalyzer(new ArchitectureOverview([], [], []))).Definition.Name
            .Should().Be("describe_architecture");
    }
}
