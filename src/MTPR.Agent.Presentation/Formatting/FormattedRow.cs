namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// A row of a table.
/// </summary>
/// <param name="Cells">The text of each cell.</param>
/// <param name="IsHeader">Whether the row names the columns.</param>
public sealed record FormattedRow(IReadOnlyList<IReadOnlyList<FormattedSpan>> Cells, bool IsHeader);
