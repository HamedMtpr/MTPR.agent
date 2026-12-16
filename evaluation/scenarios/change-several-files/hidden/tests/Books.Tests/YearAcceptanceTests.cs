using Xunit;

namespace Books.Tests;

public class YearAcceptanceTests
{
    [Fact]
    public void Book_Should_HaveNoYear_WhenNoneIsGiven() => Assert.Null(new Book("Emma", "Jane Austen").Year);

    [Fact]
    public void Book_Should_KeepItsYear() => Assert.Equal(1965, new Book("Dune", "Frank Herbert", 1965).Year);

    [Fact]
    public void PublishedIn_Should_ReturnTheBooksOfTheYear_InTheOrderOfTheCatalog()
    {
        Catalog catalog = new();

        catalog.Add(new Book("Dune", "Frank Herbert", 1965));
        catalog.Add(new Book("Emma", "Jane Austen"));
        catalog.Add(new Book("Stoner", "John Williams", 1965));
        catalog.Add(new Book("Solaris", "Stanislaw Lem", 1961));

        Assert.Equal(["Dune", "Stoner"], catalog.PublishedIn(1965).Select(book => book.Title));
        Assert.Empty(catalog.PublishedIn(1900));
    }

    [Fact]
    public void Format_Should_WriteTheYearBehindTheTitle() =>
        Assert.Equal("Dune (1965) by Frank Herbert", CatalogFormatter.Format(new Book("Dune", "Frank Herbert", 1965)));

    [Fact]
    public void Format_Should_WriteABookWithoutAYearAsBefore()
    {
        Catalog catalog = new();

        catalog.Add(new Book("Emma", "Jane Austen"));
        catalog.Add(new Book("Solaris", "Stanislaw Lem", 1961));

        Assert.Equal("Emma by Jane Austen\nSolaris (1961) by Stanislaw Lem", CatalogFormatter.Format(catalog));
    }
}
