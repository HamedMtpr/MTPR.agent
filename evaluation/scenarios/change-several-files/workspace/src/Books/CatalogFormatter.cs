namespace Books;

/// <summary>
/// Writes books as text.
/// </summary>
public static class CatalogFormatter
{
    /// <summary>
    /// Writes one book, such as "Emma by Jane Austen".
    /// </summary>
    public static string Format(Book book) => $"{book.Title} by {book.Author}";

    /// <summary>
    /// Writes the books of a catalog, one on every line.
    /// </summary>
    public static string Format(Catalog catalog) => string.Join('\n', catalog.Books.Select(Format));
}
