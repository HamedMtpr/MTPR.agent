using Xunit;

namespace Books.Tests;

public class CatalogTests
{
    [Fact]
    public void ByAuthor_Should_FindTheBooksOfAnAuthor()
    {
        Catalog catalog = new();

        catalog.Add(new Book("Emma", "Jane Austen"));
        catalog.Add(new Book("Dune", "Frank Herbert"));
        catalog.Add(new Book("Persuasion", "Jane Austen"));

        Assert.Equal(["Emma", "Persuasion"], catalog.ByAuthor("jane austen").Select(book => book.Title));
    }
}
