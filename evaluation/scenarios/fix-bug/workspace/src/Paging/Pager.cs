namespace Paging;

/// <summary>
/// Splits a list of items into pages of a fixed size.
/// </summary>
public sealed class Pager<T>
{
    private readonly IReadOnlyList<T> items;

    /// <summary>
    /// Initializes a pager.
    /// </summary>
    /// <param name="items">The items of all pages.</param>
    /// <param name="pageSize">The number of items on a full page.</param>
    public Pager(IReadOnlyList<T> items, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        this.items = items;
        PageSize = pageSize;
    }

    /// <summary>
    /// Gets the number of items on a full page.
    /// </summary>
    public int PageSize { get; }

    /// <summary>
    /// Gets the number of pages.
    /// </summary>
    public int PageCount => items.Count / PageSize;

    /// <summary>
    /// Returns the items of a page. The first page has the number 1.
    /// </summary>
    public IReadOnlyList<T> Page(int number)
    {
        if (number < 1 || number > PageCount)
        {
            throw new ArgumentOutOfRangeException(nameof(number), number, $"The pager has {PageCount} page(s).");
        }

        return [.. items.Skip((number - 1) * PageSize).Take(PageSize)];
    }
}
