using System.Globalization;

namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// A line of a difference, with its number in the file before the change and after it.
/// </summary>
/// <param name="Kind">What the line is.</param>
/// <param name="OldNumber">The number of the line before the change, from 1; <see langword="null"/> when the line was not there.</param>
/// <param name="NewNumber">The number of the line after the change, from 1; <see langword="null"/> when the line is not there any more.</param>
/// <param name="Text">The line, without the sign that says what it is.</param>
public sealed record DifferenceLine(DifferenceLineKind Kind, int? OldNumber, int? NewNumber, string Text)
{
    /// <summary>
    /// Gets the number of the line before the change as a text; empty when the line was not there.
    /// </summary>
    public string Before => textOf(OldNumber);

    /// <summary>
    /// Gets the number of the line after the change as a text; empty when the line is not there any more.
    /// </summary>
    public string After => textOf(NewNumber);

    /// <summary>
    /// Gets the sign that tells new lines from old ones also where no colour does.
    /// </summary>
    public string Sign => Kind switch
    {
        DifferenceLineKind.Added => "+",
        DifferenceLineKind.Deleted => "-",
        _ => string.Empty,
    };

    /// <summary>
    /// Gets a value indicating whether the line is new.
    /// </summary>
    public bool IsAdded => Kind == DifferenceLineKind.Added;

    /// <summary>
    /// Gets a value indicating whether the line is gone.
    /// </summary>
    public bool IsDeleted => Kind == DifferenceLineKind.Deleted;

    /// <summary>
    /// Gets a value indicating whether the line is none of the file.
    /// </summary>
    public bool IsRemark => Kind is DifferenceLineKind.Section or DifferenceLineKind.Remark;

    private static string textOf(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}
