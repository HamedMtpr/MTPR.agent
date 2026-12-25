using System.Globalization;
using System.Text;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Makes the characters of a text visible that a screen does not show, or that change the order of the characters around them. With such characters a
/// command, a path or a line of code can look like another one than the one that a person is asked to approve.
/// </summary>
internal static class VisibleText
{
    /// <summary>
    /// Writes every hidden character of a text as its number, such as <c>&lt;U+202E&gt;</c>. The line breaks and the tabs of the text stay.
    /// </summary>
    public static string Of(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal);

        if (!lines.EnumerateRunes().Any(isHidden))
        {
            return lines;
        }

        var builder = new StringBuilder();

        foreach (var rune in lines.EnumerateRunes())
        {
            builder.Append(isHidden(rune) ? string.Create(CultureInfo.InvariantCulture, $"<U+{rune.Value:X4}>") : rune.ToString());
        }

        return builder.ToString();
    }

    // Persian and Arabic text needs its joiners and direction marks, and the blocks of its letters hold signs of the category Format that are seen.
    private static bool isHidden(Rune rune) =>
        Rune.GetUnicodeCategory(rune) switch
        {
            UnicodeCategory.Control => rune.Value is not ('\t' or '\n'),
            UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator => true,
            UnicodeCategory.Format => rune.Value is not ((>= 0x0600 and <= 0x08FF) or (>= 0x200C and <= 0x200F)),
            _ => isBlank(rune.Value),
        };

    // Letters and marks that are drawn as nothing: the fillers of Hangul, the empty pattern of Braille, the joiner of graphemes, and the marks that
    // choose the form of the character before them, except for the two that an emoji needs.
    private static bool isBlank(int value) =>
        value is 0x034F or 0x115F or 0x1160 or 0x2800 or 0x3164 or 0xFFA0 or (>= 0xE0100 and <= 0xE01EF) or (>= 0xFE00 and <= 0xFE0D);
}
