using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class SymbolIndexTests : RepositoryTestBase
{
    [Fact]
    public async Task GetSnapshotAsync_Should_IndexTheCSharpFilesOfTheWorkspace()
    {
        WriteFile("src/Order.cs", "namespace Shop; public class Order { public void Pay() { } }");
        WriteFile("src/Money.cs", "namespace Shop; public struct Money { }");
        WriteFile("src/obj/Generated.cs", "class Generated { }");
        WriteFile("bin/Copy.cs", "class Copy { }");
        WriteFile("README.md", "# class NotCode");

        var actual = await createIndex().GetSnapshotAsync(TestContext.Current.CancellationToken);

        actual.SkippedFiles.Should().Be(0);
        actual.Files.Select(file => file.Path).Should().Equal("src/Money.cs", "src/Order.cs");
        actual.Files.SelectMany(file => file.Symbols).Select(symbol => symbol.QualifiedName)
            .Should().Equal("Shop.Money", "Shop.Order", "Shop.Order.Pay");
    }

    [Fact]
    public async Task GetSnapshotAsync_Should_FollowTheChangesOfTheWorkspace()
    {
        var index = createIndex();

        WriteFile("Order.cs", "class Order { }");
        WriteFile("Money.cs", "class Money { }");
        var before = await index.GetSnapshotAsync(TestContext.Current.CancellationToken);

        WriteFile("Order.cs", "class Other { }");
        File.Delete(PathOf("Money.cs"));
        WriteFile("Added.cs", "class Added { }");
        var after = await index.GetSnapshotAsync(TestContext.Current.CancellationToken);

        names(before).Should().Equal("Money", "Order");
        names(after).Should().Equal("Added", "Other");
    }

    [Fact]
    public async Task GetSnapshotAsync_Should_CountTheFilesBeyondTheLimit()
    {
        WriteFile("A.cs", "class A { }");
        WriteFile("B.cs", "class B { }");
        WriteFile("C.cs", "class C { }");

        var actual = await createIndex(new KnowledgeOptions(maxIndexedFiles: 1)).GetSnapshotAsync(TestContext.Current.CancellationToken);

        names(actual).Should().Equal("A");
        actual.SkippedFiles.Should().Be(2);
    }

    [Fact]
    public async Task GetSnapshotAsync_Should_CountTheFilesThatAreTooLargeOrCannotBeRead()
    {
        WriteFile("Small.cs", "class S { }");
        WriteFile("Large.cs", $"class L {{ }} // {new string('x', 100)}");
        var index = new SymbolIndex(Root, new StubRepositoryScanner("Gone.cs", "Large.cs", "Small.cs"), new KnowledgeOptions(maxFileBytes: 50));

        var actual = await index.GetSnapshotAsync(TestContext.Current.CancellationToken);

        names(actual).Should().Equal("S");
        actual.SkippedFiles.Should().Be(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_WorkspaceRootIsBlank(string root)
    {
        var act = () => new SymbolIndex(root, new RepositoryScanner(), new KnowledgeOptions());

        act.Should().Throw<ArgumentException>();
    }

    private SymbolIndex createIndex(KnowledgeOptions? options = null) =>
        new(Root, new RepositoryScanner(), options ?? new KnowledgeOptions());

    private static IEnumerable<string> names(SymbolIndexSnapshot snapshot) =>
        snapshot.Files.SelectMany(file => file.Symbols).Select(symbol => symbol.Name);
}
