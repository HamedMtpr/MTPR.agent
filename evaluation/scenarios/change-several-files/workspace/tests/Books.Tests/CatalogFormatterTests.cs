using Xunit;

namespace Books.Tests;

public class CatalogFormatterTests
{
    [Fact]
    public void Format_Should_WriteTheTitleAndTheAuthor() =>
        Assert.Equal("Emma by Jane Austen", CatalogFormatter.Format(new Book("Emma", "Jane Austen")));

    [Fact]
    public void Format_Should_WriteOneBookOnEveryLine()
    {
        Catalog catalog = new();

        catalog.Add(new Book("Emma", "Jane Austen"));
        catalog.Add(new Book("Dune", "Frank Herbert"));

        Assert.Equal("Emma by Jane Austen\nDune by Frank Herbert", CatalogFormatter.Format(catalog));
    }
}
