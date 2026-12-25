namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// A block of a formatted text, such as a paragraph, an item of a list or some lines of code.
/// </summary>
/// <param name="Kind">What the block is.</param>
/// <param name="Spans">The text of the block; empty for a table and for a separator.</param>
public sealed record FormattedBlock(FormattedBlockKind Kind, IReadOnlyList<FormattedSpan> Spans)
{
    /// <summary>
    /// Gets the level of a heading, from 1, and for any other block how deep it lies in lists, from 0.
    /// </summary>
    public int Level { get; init; }

    /// <summary>
    /// Gets what stands before an item of a list, such as <c>2.</c>, and the language of lines of code; empty when there is none.
    /// </summary>
    public string Marker { get; init; } = string.Empty;

    /// <summary>
    /// Gets the rows of a table; empty for any other block.
    /// </summary>
    public IReadOnlyList<FormattedRow> Rows { get; init; } = [];

    /// <summary>
    /// Gets the text of the block without its styles.
    /// </summary>
    public string Text => string.Concat(Spans.Select(span => span.Text));

    /// <summary>
    /// Gets a value indicating whether the block is read from right to left. The code in it does not count, because code has one direction only,
    /// whatever the language around it is.
    /// </summary>
    public bool IsRightToLeft => ReadingDirection.IsRightToLeft(Words);

    /// <summary>
    /// Gets the text of the block, or of the cells of a table, without the code in it.
    /// </summary>
    internal string Words =>
        string.Concat(
            Rows.SelectMany(row => row.Cells)
                .Append(Spans)
                .SelectMany(spans => spans)
                .Where(span => !span.Styles.HasFlag(FormattedStyles.Code))
                .Select(span => span.Text));
}
