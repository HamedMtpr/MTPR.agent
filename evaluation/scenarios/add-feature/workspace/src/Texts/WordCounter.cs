namespace Texts;

/// <summary>
/// Counts the words of a text.
/// </summary>
public static class WordCounter
{
    /// <summary>
    /// Returns the number of words of a text. Words are separated by white space.
    /// </summary>
    public static int Count(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
