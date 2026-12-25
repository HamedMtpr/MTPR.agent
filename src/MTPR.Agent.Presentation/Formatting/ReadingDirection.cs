using System.Text;
using System.Text.RegularExpressions;

namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// Tells in which direction a text is read. A text in Persian or Arabic that is about code has Latin names in it, also as its first word,
/// so the share of its letters decides and not the first of them.
/// </summary>
public static partial class ReadingDirection
{
    private const double decisiveShare = 0.3;

    // Characters that no screen shows: a letter of no width that is read from left to right, and the two that keep what is between them as one.
    private const char mark = '\u200E';
    private const char isolate = '\u2066';
    private const char endOfIsolate = '\u2069';

    /// <summary>
    /// Tells whether a text is read from right to left.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when enough of its letters belong to a script that is read from right to left.</returns>
    public static bool IsRightToLeft(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var letters = 0;
        var fromTheRight = 0;

        foreach (var letter in text.EnumerateRunes().Where(Rune.IsLetter))
        {
            letters++;

            if (isFromTheRight(letter.Value))
            {
                fromTheRight++;
            }
        }

        return fromTheRight > 0 && fromTheRight >= letters * decisiveShare;
    }

    /// <summary>
    /// Prepares a text that is read from right to left for the screen. The signs at the edge of a Latin word, as in <c>C#</c>, <c>.NET</c> and
    /// <c>Parse()</c>, have no direction of their own and would move to its other side, so they get the one of their word.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, with a mark that no screen shows beside such signs.</returns>
    public static string KeepSigns(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return signsAfterWord().Replace(signsBeforeWord().Replace(text, $"{mark}$0"), $"$0{mark}");
    }

    /// <summary>
    /// Prepares code that stands in a text which is read from right to left for the screen, so that its signs stay in their order.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The code; between two characters that no screen shows when it begins or ends with a sign.</returns>
    public static string KeepCode(string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);

        return char.IsAsciiLetterOrDigit(code[0]) && char.IsAsciiLetterOrDigit(code[^1]) ? code : $"{isolate}{code}{endOfIsolate}";
    }

    // Hebrew, Arabic and the scripts between and after them, with the forms in which older texts write their letters.
    private static bool isFromTheRight(int letter) =>
        letter is (>= 0x0590 and <= 0x08FF)
            or (>= 0xFB1D and <= 0xFDFF)
            or (>= 0xFE70 and <= 0xFEFF)
            or (>= 0x10800 and <= 0x10FFF)
            or (>= 0x1E800 and <= 0x1EFFF);

    // The signs of .NET, --no-build, /api and @name.
    [GeneratedRegex(@"(?<![^\s([""'\u00AB])[.\-/\\@$#~]+(?=[A-Za-z])", RegexOptions.CultureInvariant)]
    private static partial Regex signsBeforeWord();

    // The signs of C#, C++, src/, Parse(), Parse(text), items[0] and List<int>.
    [GeneratedRegex(@"(?<=[A-Za-z0-9])(?:[#+*/]|\([\w,.""']*\)|\[\w*\]|<[\w,?]+>)+(?![A-Za-z0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex signsAfterWord();
}
