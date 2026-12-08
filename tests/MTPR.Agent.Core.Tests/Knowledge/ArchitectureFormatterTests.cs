using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class ArchitectureFormatterTests : UnitTest
{
    private static readonly ArchitectureOverview overview = new(
        [
            new("Core", "src/Core/Core.csproj", "library", ["net10.0", "net8.0"], 0, [], ["Roslyn", "Json"]),
            new("Core.Tests", "tests/Core.Tests/Core.Tests.csproj", "test", [], 1, ["Core", "Utilities"], [])
        ],
        [
            new("Shop", 3, ["Core"], ["Shop.Money", "Shop.Tax"], false),
            new("Shop.Tests", 1, ["Core.Tests"], ["Shop"], true),
            new("Tools", 2, [], [], false)
        ],
        []);

    [Fact]
    public void Format_Should_ListProjectsAndEveryNamespaceWithItsImports_When_Detailed()
    {
        var actual = ArchitectureFormatter.Format(overview, detailed: true);

        actual.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "Projects, dependencies first:",
            "- Core (library, net10.0, net8.0) at src/Core/Core.csproj",
            "  packages: Roslyn, Json",
            "- Core.Tests (test) at tests/Core.Tests/Core.Tests.csproj",
            "  depends on: Core, Utilities",
            "Namespaces:",
            "- Shop: 3 types in Core; uses Shop.Money, Shop.Tax",
            "- Shop.Tests: 1 types in Core.Tests; uses Shop",
            "- Tools: 2 types");
    }

    [Fact]
    public void Format_Should_LeaveOutTestNamespacesAndImports_When_NotDetailed()
    {
        var actual = ArchitectureFormatter.Format(overview, detailed: false);

        actual.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "Projects, dependencies first:",
            "- Core (library, net10.0, net8.0) at src/Core/Core.csproj",
            "  packages: Roslyn, Json",
            "- Core.Tests (test) at tests/Core.Tests/Core.Tests.csproj",
            "  depends on: Core, Utilities",
            "Namespaces:",
            "- Shop: 3 types in Core",
            "- Tools: 2 types");
    }

    [Fact]
    public void Format_Should_ShowTheDependencyCycle()
    {
        var cyclic = new ArchitectureOverview([new("A", "A.csproj", "library", [], -1, ["B"], [])], [], ["A", "B", "A"]);

        var actual = ArchitectureFormatter.Format(cyclic, detailed: true);

        actual.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "Projects, dependencies first:",
            "- A (library) at A.csproj",
            "  depends on: B",
            "Dependency cycle: A -> B -> A");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Format_Should_ReturnNothing_When_WorkspaceIsEmpty(bool detailed)
    {
        var actual = ArchitectureFormatter.Format(new ArchitectureOverview([], [], []), detailed);

        actual.Should().BeEmpty();
    }

    [Fact]
    public void Format_Should_ReturnNothing_When_OnlyTestNamespacesExistAndDetailsAreLeftOut()
    {
        var onlyTests = new ArchitectureOverview([], [new("Shop.Tests", 1, ["Core.Tests"], [], true)], []);

        var actual = ArchitectureFormatter.Format(onlyTests, detailed: false);

        actual.Should().BeEmpty();
    }
}
