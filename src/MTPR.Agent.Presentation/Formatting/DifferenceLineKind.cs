namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// What a line of a difference is.
/// </summary>
public enum DifferenceLineKind
{
    /// <summary>It begins a part of the file, and says which lines of the file the part shows.</summary>
    Section,

    /// <summary>A line that stays as it is.</summary>
    Unchanged,

    /// <summary>A line that is new.</summary>
    Added,

    /// <summary>A line that is gone.</summary>
    Deleted,

    /// <summary>It is no line of the file, but says something about the difference.</summary>
    Remark,
}
