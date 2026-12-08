using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class ReferenceFinderTests : RepositoryTestBase
{
    [Fact]
    public async Task FindAsync_Should_FindTheNameInEveryCSharpFileOfTheWorkspace()
    {
        WriteFile("src/Order.cs", "namespace Shop;\npublic class Order { }");
        WriteFile("src/Invoice.cs", "namespace Shop;\npublic class Invoice\n{\n    Order order = new Order();\n}");
        WriteFile("tests/OrderTests.cs", "class OrderTests { void Create() => new Order(); }");
        WriteFile("src/obj/Generated.cs", "class Generated : Order { }");
        WriteFile("docs/Order.md", "# Order");

        var actual = await createFinder().FindAsync("Order", TestContext.Current.CancellationToken);

        actual.SkippedFiles.Should().Be(0);
        actual.References.Select(reference => $"{reference.Path}:{reference.Line}: {reference.Role}").Should().Equal(
            "src/Invoice.cs:4: Type",
            "src/Invoice.cs:4: Creation",
            "src/Order.cs:2: Declaration",
            "tests/OrderTests.cs:1: Creation");
    }

    [Fact]
    public async Task FindAsync_Should_DescribeAPlace()
    {
        WriteFile("src/Invoice.cs", "namespace Shop;\npublic class Invoice\n{\n    void Pay() { Order.Create(); }\n}");

        var actual = await createFinder().FindAsync("Order", TestContext.Current.CancellationToken);

        actual.References.Should().Equal(
            new SymbolReference("src/Invoice.cs", 4, SymbolReferenceRole.Use, "Shop.Invoice.Pay", "void Pay() { Order.Create(); }"));
    }

    [Fact]
    public async Task FindAsync_Should_FindNothing_When_NoFileContainsTheName()
    {
        WriteFile("src/Invoice.cs", "class Invoice { }");

        var actual = await createFinder().FindAsync("Order", TestContext.Current.CancellationToken);

        actual.References.Should().BeEmpty();
        actual.SkippedFiles.Should().Be(0);
    }

    [Fact]
    public async Task FindAsync_Should_FollowTheChangesOfTheWorkspace()
    {
        var finder = createFinder();

        WriteFile("Invoice.cs", "class Invoice { Order order; }");
        var before = await finder.FindAsync("Order", TestContext.Current.CancellationToken);

        WriteFile("Invoice.cs", "class Invoice { }");
        WriteFile("Added.cs", "class Added : Order { }");
        var after = await finder.FindAsync("Order", TestContext.Current.CancellationToken);

        before.References.Select(reference => reference.Path).Should().Equal("Invoice.cs");
        after.References.Select(reference => reference.Path).Should().Equal("Added.cs");
    }

    [Fact]
    public async Task FindAsync_Should_CountTheFilesBeyondTheLimit()
    {
        WriteFile("A.cs", "class A : Order { }");
        WriteFile("B.cs", "class B : Order { }");
        WriteFile("C.cs", "class C : Order { }");

        var actual = await createFinder(new KnowledgeOptions(maxIndexedFiles: 1)).FindAsync("Order", TestContext.Current.CancellationToken);

        actual.References.Select(reference => reference.Path).Should().Equal("A.cs");
        actual.SkippedFiles.Should().Be(2);
    }

    [Fact]
    public async Task FindAsync_Should_CountTheFilesThatAreTooLargeOrCannotBeRead()
    {
        WriteFile("Small.cs", "class S : Order { }");
        WriteFile("Large.cs", $"class L : Order {{ }} // {new string('x', 100)}");
        var finder = new ReferenceFinder(Root, new StubRepositoryScanner("Gone.cs", "Large.cs", "Small.cs"), new KnowledgeOptions(maxFileBytes: 50));

        var actual = await finder.FindAsync("Order", TestContext.Current.CancellationToken);

        actual.References.Select(reference => reference.Path).Should().Equal("Small.cs");
        actual.SkippedFiles.Should().Be(2);
    }

    [Fact]
    public async Task FindAsync_Should_Stop_When_Cancelled()
    {
        WriteFile("Order.cs", "class Order { }");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => createFinder().FindAsync("Order", cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task FindAsync_Should_Throw_When_NameIsBlank(string name)
    {
        var act = () => createFinder().FindAsync(name, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_WorkspaceRootIsBlank(string root)
    {
        var act = () => new ReferenceFinder(root, new RepositoryScanner(), new KnowledgeOptions());

        act.Should().Throw<ArgumentException>();
    }

    private ReferenceFinder createFinder(KnowledgeOptions? options = null) =>
        new(Root, new RepositoryScanner(), options ?? new KnowledgeOptions());
}
