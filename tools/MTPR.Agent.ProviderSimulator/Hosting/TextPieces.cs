namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Cuts a text into the chunks of a stream, and at the token limit of a request.
/// </summary>
internal static class TextPieces
{
    /// <returns>The text in pieces of the given number of characters; the last piece is shorter.</returns>
    public static IEnumerable<string> Split(string text, int size)
    {
        for (var start = 0; start < text.Length;)
        {
            var length = lengthOf(text, start, size);

            yield return text.Substring(start, length);

            start += length;
        }
    }

    /// <returns>The beginning of the text with the given number of characters.</returns>
    public static string Cut(string text, int size) => text[..lengthOf(text, 0, size)];

    // A character outside the basic plane takes two places. A piece that would end between them takes the second one as well.
    private static int lengthOf(string text, int start, int size)
    {
        var rest = text.Length - start;
        var length = Math.Min(size, rest);

        return length < rest && char.IsHighSurrogate(text[start + length - 1]) ? length + 1 : length;
    }
}
