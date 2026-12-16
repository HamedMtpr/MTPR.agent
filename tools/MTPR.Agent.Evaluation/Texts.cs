namespace MTPR.Agent.Evaluation;

/// <summary>
/// Small operations on the texts that the evaluation reads and writes.
/// </summary>
internal static class Texts
{
    private const string omission = "...";
    private const int longestTail = 600;

    /// <returns>The text on one line, and cut off after the given number of characters.</returns>
    public static string Shorten(string text, int longest)
    {
        var line = string.Join(' ', Lines(text));

        return line.Length <= longest ? line : line[..longest] + omission;
    }

    /// <returns>The end of the output of a command, which is where a command says why it failed.</returns>
    public static string Tail(string output)
    {
        var text = WithLineFeeds(output).Trim();

        return text.Length <= longestTail ? text : omission + text[^longestTail..];
    }

    /// <returns>The texts in quotation marks, separated by commas.</returns>
    public static string Quote(IEnumerable<string> texts) => string.Join(", ", texts.Select(text => $"'{text}'"));

    /// <returns>The text with line feeds as its line ends, whatever system wrote it.</returns>
    public static string WithLineFeeds(string text) => text.ReplaceLineEndings("\n");

    /// <returns>The lines of the text that are not empty, without the spaces around them.</returns>
    public static string[] Lines(string text) =>
        WithLineFeeds(text).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
