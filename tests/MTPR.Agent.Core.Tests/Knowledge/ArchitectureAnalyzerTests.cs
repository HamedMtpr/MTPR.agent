using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class ArchitectureAnalyzerTests : UnitTest
{
    private static readonly ProjectDependencies core = KnowledgeTestData.Project("src/Core/Core.csproj", packages: ["Roslyn"], targetFrameworks: ["net10.0"]);
    private static readonly ProjectDependencies app = KnowledgeTestData.Project("src/App/App.csproj", outputType: "exe", layer: 1, dependencies: ["src/Core/Core.csproj"]);
    private static readonly ProjectDependencies tests = KnowledgeTestData.Project("tests/Core.Tests/Core.Tests.csproj", isTestProject: true, outputType: "Exe", layer: 1, dependencies: ["src/Core/Core.csproj"]);

    [Fact]
    public async Task AnalyzeAsync_Should_DescribeEveryProject_WithItsRoleAndTheNamesOfItsDependencies()
    {
        var analyzer = createAnalyzer(new DependencyGraph([core, app, tests], []));

        var actual = await analyzer.AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Cycle.Should().BeEmpty();
        actual.Projects.Should().BeEquivalentTo(
            [
                new ProjectArchitecture("Core", "src/Core/Core.csproj", "library", ["net10.0"], 0, [], ["Roslyn"]),
                new ProjectArchitecture("App", "src/App/App.csproj", "executable", [], 1, ["Core"], []),
                new ProjectArchitecture("Core.Tests", "tests/Core.Tests/Core.Tests.csproj", "test", [], 1, ["Core"], [])
            ],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task AnalyzeAsync_Should_SummarizeEveryNamespace_WithItsTypesProjectsAndImports()
    {
        var analyzer = createAnalyzer(
            new DependencyGraph([core, app, tests], []),
            file("src/Core/Order.cs", ["Shop.Money", "System", "Shop"], type("Order", "Shop"), member("Pay", "Shop"), type("Line", "Shop")),
            file("src/Core/Money.cs", [], type("Money", "Shop.Money")),
            file("src/App/Program.cs", ["Shop"], type("Program", "Shop.App")),
            file("tests/Core.Tests/OrderTests.cs", ["Shop", "Xunit"], type("OrderTests", "Shop.Tests")),
            file("tests/Core.Tests/Helpers.cs", [], type("Helper", "Shop")),
            file("tools/Script.cs", ["Shop"], type("Script", "Tools"), type("Global", "")));

        var actual = await analyzer.AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Namespaces.Should().BeEquivalentTo(
            [
                new NamespaceSummary("Shop", 3, ["Core", "Core.Tests"], ["Shop.Money"], false),
                new NamespaceSummary("Shop.App", 1, ["App"], ["Shop"], false),
                new NamespaceSummary("Shop.Money", 1, ["Core"], [], false),
                new NamespaceSummary("Shop.Tests", 1, ["Core.Tests"], ["Shop"], true),
                new NamespaceSummary("Tools", 1, [], ["Shop"], false)
            ],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task AnalyzeAsync_Should_AssignAFileToTheNearestProject()
    {
        var root = KnowledgeTestData.Project("Root.csproj");
        var nested = KnowledgeTestData.Project("src/Nested/Nested.csproj");
        var analyzer = createAnalyzer(
            new DependencyGraph([root, nested], []),
            file("Program.cs", [], type("Program", "A")),
            file("src/Nested/Deep/Thing.cs", [], type("Thing", "B")),
            file("src/Other/Thing.cs", [], type("Thing", "C")));

        var actual = await analyzer.AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Namespaces.Select(summary => $"{summary.Name}: {string.Join(',', summary.Projects)}")
            .Should().Equal("A: Root", "B: Nested", "C: Root");
    }

    /// <summary>
    /// Every path comes from the file system, so another case is another directory.
    /// </summary>
    [Fact]
    public async Task AnalyzeAsync_Should_TellTwoProjectsApart_When_TheirDirectoriesDifferOnlyInCase()
    {
        var upper = KnowledgeTestData.Project("src/App/Upper.csproj");
        var lower = KnowledgeTestData.Project("src/app/Lower.csproj");
        var analyzer = createAnalyzer(
            new DependencyGraph([upper, lower], []),
            file("src/App/First.cs", [], type("First", "A")),
            file("src/app/Second.cs", [], type("Second", "B")));

        var actual = await analyzer.AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Namespaces.Select(summary => $"{summary.Name}: {string.Join(',', summary.Projects)}").Should().Equal("A: Upper", "B: Lower");
    }

    [Fact]
    public async Task AnalyzeAsync_Should_NameTheProjectsOfACycle()
    {
        var analyzer = createAnalyzer(new DependencyGraph([core, app], [core.Path, app.Path, core.Path]));

        var actual = await analyzer.AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Cycle.Should().Equal("Core", "App", "Core");
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReturnAnEmptyOverview_When_WorkspaceIsEmpty()
    {
        var actual = await createAnalyzer(new DependencyGraph([], [])).AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(new ArchitectureOverview([], [], []));
    }

    private static ArchitectureAnalyzer createAnalyzer(DependencyGraph graph, params SourceFileSymbols[] files) =>
        new(new StubDependencyGraphAnalyzer(graph), new StubSymbolIndex(files));

    private static SourceFileSymbols file(string path, string[] usings, params CodeSymbol[] symbols) =>
        new(path, usings, symbols);

    private static CodeSymbol type(string name, string @namespace) =>
        KnowledgeTestData.Symbol(name, CodeSymbolKind.Class, @namespace: @namespace);

    private static CodeSymbol member(string name, string @namespace) =>
        KnowledgeTestData.Symbol(name, CodeSymbolKind.Method, @namespace: @namespace);
}
