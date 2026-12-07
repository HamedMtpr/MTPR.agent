using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class KnowledgeContextProviderTests : UnitTest
{
    private static readonly ContextRequest request = new("Change how an order is paid.");

    [Fact]
    public async Task Architecture_Should_DescribeTheWorkspaceWithoutTestNamespacesAndImports()
    {
        var overview = new ArchitectureOverview(
            [new("Core", "src/Core/Core.csproj", "library", [], 0, [], [])],
            [new("Shop", 2, ["Core"], ["Shop.Money"], false), new("Shop.Tests", 1, ["Core.Tests"], [], true)],
            []);
        var provider = new ArchitectureContextProvider(new StubArchitectureAnalyzer(overview));

        var actual = await provider.GetContextAsync(request, TestContext.Current.CancellationToken);

        var section = actual.Should().ContainSingle().Which;

        section.Title.Should().Be("Architecture");
        section.Content.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "Projects, dependencies first:",
            "- Core (library) at src/Core/Core.csproj",
            "Namespaces:",
            "- Shop: 2 types in Core");
    }

    [Fact]
    public async Task Architecture_Should_ProvideNoText_When_WorkspaceIsEmpty()
    {
        var provider = new ArchitectureContextProvider(new StubArchitectureAnalyzer(new ArchitectureOverview([], [], [])));

        var actual = await provider.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().ContainSingle().Which.Content.Should().BeEmpty();
    }

    [Fact]
    public async Task Memory_Should_ProvideTheEntriesThatMatchTheTask_FollowedByTheLatestEntries()
    {
        var store = new InMemoryMemoryStore(
            KnowledgeTestData.Note("Payment", "An order is paid through the gateway.", daysAgo: 40),
            KnowledgeTestData.Note("Style", "Use file-scoped namespaces.", daysAgo: 30),
            KnowledgeTestData.Run("Add invoices", "Succeeded: invoices were added.", daysAgo: 3),
            KnowledgeTestData.Run("Fix rounding", "Failed: the build is broken.", daysAgo: 2),
            KnowledgeTestData.Note("Release", "Tag the commit.", daysAgo: 1),
            KnowledgeTestData.Run("Rename order", "Succeeded: the order type was renamed.", daysAgo: 0));
        var provider = new MemoryContextProvider(store);

        var actual = await provider.GetContextAsync(request, TestContext.Current.CancellationToken);

        var section = actual.Should().ContainSingle().Which;

        section.Title.Should().Be("Memory");

        // The entries about orders come first, the best match in front; the three latest entries follow without repeating one.
        section.Content.ReplaceLineEndings("\n").Split('\n').Where(line => line.StartsWith('[')).Should().Equal(
            "[2026-10-28 note] Payment",
            "[2026-12-07 run] Rename order",
            "[2026-12-06 note] Release",
            "[2026-12-05 run] Fix rounding");
    }

    [Fact]
    public async Task Memory_Should_ProvideNoText_When_NothingIsRemembered()
    {
        var provider = new MemoryContextProvider(new InMemoryMemoryStore());

        var actual = await provider.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().ContainSingle().Which.Content.Should().BeEmpty();
    }

    [Fact]
    public async Task RetrievedKnowledge_Should_ProvideTheDocumentationThatMatchesTheTask()
    {
        var documentation = new StubDocumentationIndex(
            new DocumentSection("docs/payment.md", "Payment > Card", 12, "A card is charged once."),
            new DocumentSection("C:/handbook/rules.md", "Rules", 1, "Every order needs an invoice."),
            new DocumentSection("docs/other.md", "Other", 1, "Not returned because of the limit."));
        var provider = new RetrievedKnowledgeContextProvider(documentation, maxSections: 2);

        var actual = await provider.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            new ContextSection("Documentation: docs/payment.md > Payment > Card", "A card is charged once."),
            new ContextSection("Documentation: C:/handbook/rules.md > Rules", "Every order needs an invoice."));
        documentation.Searches.Should().Equal(("Change how an order is paid.", 2));
    }

    [Fact]
    public async Task RetrievedKnowledge_Should_ProvideNothing_When_NoDocumentationMatches()
    {
        var provider = new RetrievedKnowledgeContextProvider(new StubDocumentationIndex(), maxSections: 3);

        var actual = await provider.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }
}
