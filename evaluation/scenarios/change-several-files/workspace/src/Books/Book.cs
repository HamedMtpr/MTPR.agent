namespace Books;

/// <summary>
/// A book of the catalog.
/// </summary>
/// <param name="Title">The title of the book.</param>
/// <param name="Author">The author of the book.</param>
public sealed record Book(string Title, string Author);
