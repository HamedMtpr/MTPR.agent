using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Repositories;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class DocumentationIndexTests : RepositoryTestBase
{
    [Fact]
    public async Task SearchAsync_Should_FindTheSectionsOfTheWorkspaceDocumentation()
    {
        WriteFile("README.md", "# Shop\nSells things.\n## Orders\nAn order has lines.");
        WriteFile("docs/guide.markdown", "# Guide\n## Payment\nAn order is paid by card.");

        var actual = await createIndex().SearchAsync("order paid", 10, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            new DocumentSection("docs/guide.markdown", "Guide > Payment", 2, "An order is paid by card."),
            new DocumentSection("README.md", "Shop > Orders", 3, "An order has lines."));
    }

    [Fact]
    public async Task SearchAsync_Should_IgnoreOtherFilesAndBuildOutput()
    {
        WriteFile("notes.txt", "# Orders\nAn order.");
        WriteFile("Order.cs", "// An order.");
        WriteFile("bin/README.md", "# Orders\nAn order.");

        var actual = await createIndex().SearchAsync("order", 10, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchAsync_Should_FindTheSectionsOfKnowledgeDirectories_UnderTheirAbsolutePath()
    {
        var handbook = Directory.CreateDirectory(PathOf("../handbook-" + Guid.NewGuid().ToString("N"))).FullName;

        try
        {
            File.WriteAllText(Path.Combine(handbook, "rules.md"), "# Rules\nEvery order needs an invoice.");
            WriteFile("README.md", "# Shop\nSells things.");
            var options = new KnowledgeOptions(knowledgeDirectories: [handbook, PathOf("missing")]);

            var actual = await createIndex(options).SearchAsync("invoice", 10, TestContext.Current.CancellationToken);

            actual.Should().Equal(
                new DocumentSection($"{handbook.Replace('\\', '/')}/rules.md", "Rules", 1, "Every order needs an invoice."));
        }
        finally
        {
            Directory.Delete(handbook, recursive: true);
        }
    }

    [Fact]
    public async Task SearchAsync_Should_FollowTheChangesOfTheDocumentation()
    {
        var index = createIndex();

        WriteFile("README.md", "# Shop\nSells apples.");
        var before = await index.SearchAsync("pears", 10, TestContext.Current.CancellationToken);

        WriteFile("README.md", "# Shop\nSells pears.");
        var after = await index.SearchAsync("pears", 10, TestContext.Current.CancellationToken);

        before.Should().BeEmpty();
        after.Should().ContainSingle().Which.Content.Should().Be("Sells pears.");
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnAtMostTheLimit()
    {
        WriteFile("README.md", "# A\norder\n# B\norder\n# C\norder");

        var actual = await createIndex().SearchAsync("order", 2, TestContext.Current.CancellationToken);

        actual.Should().HaveCount(2);
    }

    [Fact]
    public async Task SearchAsync_Should_ReadAtMostTheConfiguredNumberOfFiles()
    {
        WriteFile("a.md", "# A\nfirst order");
        WriteFile("b.md", "# B\nsecond order");

        var actual = await createIndex(new KnowledgeOptions(maxIndexedFiles: 1)).SearchAsync("order", 10, TestContext.Current.CancellationToken);

        actual.Should().ContainSingle().Which.Path.Should().Be("a.md");
    }

    [Fact]
    public async Task SearchAsync_Should_CountTheHeadingsMoreThanTheText()
    {
        WriteFile("a.md", "# Payment\nHow money arrives.\n# Orders\nA payment belongs to an order.");

        var actual = await createIndex().SearchAsync("payment", 10, TestContext.Current.CancellationToken);

        actual.Select(section => section.Title).Should().Equal("Payment", "Orders");
    }

    [Fact]
    public async Task SearchAsync_Should_Throw_When_QueryIsNull()
    {
        var act = () => createIndex().SearchAsync(null!, 10, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task SearchAsync_Should_Throw_When_LimitIsNotPositive()
    {
        var act = () => createIndex().SearchAsync("order", 0, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_WorkspaceRootIsBlank(string root)
    {
        var act = () => new DocumentationIndex(root, new RepositoryScanner(), new KnowledgeOptions());

        act.Should().Throw<ArgumentException>();
    }

    private DocumentationIndex createIndex(KnowledgeOptions? options = null) =>
        new(Root, new RepositoryScanner(), options ?? new KnowledgeOptions());
}
