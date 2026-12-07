namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Helpers that keep text for the instructions of a run within its limits.
/// </summary>
internal static class ContextText
{
    public const string ShortenedNotice = "[Shortened by the host because the context limit was reached.]";

    private const string defaultTitle = "Context";
    private const string omission = " [...]";
    private const int maxTitleCharacters = 100;

    public static string SingleLine(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string NormalizeTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return defaultTitle;
        }

        var line = SingleLine(title);

        return line.Length <= maxTitleCharacters ? line : Cut(line, maxTitleCharacters);
    }

    // A text is never cut between the two characters of a surrogate pair, which would leave an invalid string.
    public static string Cut(string text, int length) =>
        text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];

    public static string Shorten(string text, int limit) =>
        text.Length <= limit ? text : $"{Cut(text, limit)}{omission}";
}
