namespace Books;

/// <summary>
/// The books of a library, in the order in which they were added.
/// </summary>
public sealed class Catalog
{
    private readonly List<Book> books = [];

    /// <summary>
    /// Gets the books in the order in which they were added.
    /// </summary>
    public IReadOnlyList<Book> Books => books;

    /// <summary>
    /// Adds a book.
    /// </summary>
    public void Add(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        books.Add(book);
    }

    /// <summary>
    /// Returns the books of an author, whatever the case of the name.
    /// </summary>
    public IReadOnlyList<Book> ByAuthor(string author) =>
        [.. books.Where(book => book.Author.Equals(author, StringComparison.OrdinalIgnoreCase))];
}
