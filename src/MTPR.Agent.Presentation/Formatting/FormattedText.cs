namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// Reads a text in which signs give the words their form, as language models write it: headings, lists, code, tables and bold words in Markdown.
/// Only what the texts of the agent use is read, and nothing is lost: what is no sign of a form stays in the text as it was written.
/// </summary>
public static class FormattedText
{
    /// <summary>
    /// Reads a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The blocks of the text, the first one first.</returns>
    public static IReadOnlyList<FormattedBlock> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return new BlockReader(text).Read();
    }

    /// <summary>
    /// Tells whether a text as a whole is read from right to left. All its blocks stand on that side, also one that is itself read the other
    /// way, such as an item of a list with nothing but the name of a file.
    /// </summary>
    /// <param name="blocks">The blocks of the text.</param>
    /// <returns><see langword="true"/> when enough of the letters outside of its code belong to a script that is read from right to left.</returns>
    public static bool IsRightToLeft(IReadOnlyList<FormattedBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);

        return ReadingDirection.IsRightToLeft(string.Concat(blocks.Select(block => block.Words)));
    }
}
