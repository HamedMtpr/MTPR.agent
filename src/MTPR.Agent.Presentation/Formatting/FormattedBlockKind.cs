namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// What a block of a formatted text is.
/// </summary>
public enum FormattedBlockKind
{
    /// <summary>Lines of text that belong together.</summary>
    Paragraph,

    /// <summary>The title of what comes after it.</summary>
    Heading,

    /// <summary>An item of a list, with the sign or the number before it.</summary>
    ListItem,

    /// <summary>A text that is quoted.</summary>
    Quote,

    /// <summary>Lines of code, which are shown as they are.</summary>
    Code,

    /// <summary>A table.</summary>
    Table,

    /// <summary>A line that separates what comes before it from what comes after it.</summary>
    Separator,
}
