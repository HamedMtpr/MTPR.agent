using System.Globalization;
using System.Text;

namespace MTPR.Agent.Presentation;

/// <summary>
/// Reads the numbers that a user writes, and writes numbers for the user. A number has a decimal point and no separators between its other
/// digits, whatever the culture of the machine is: <c>0,5</c> is one half for some users and no number for others, so it is not guessed.
/// </summary>
internal static class NumberText
{
    private const char arabicDecimalPoint = '\u066B';

    /// <summary>
    /// Reads a number that is not negative.
    /// </summary>
    /// <param name="text">What the user wrote. The digits can be the ones of any script, such as the Persian ones.</param>
    /// <param name="number">Receives the number.</param>
    /// <returns><see langword="true"/> when the text is a number.</returns>
    public static bool TryRead(string text, out decimal number)
    {
        StringBuilder plain = new();

        foreach (var character in text.Trim())
        {
            var digit = CharUnicodeInfo.GetDecimalDigitValue(character);

            plain.Append(digit >= 0 ? (char)('0' + digit) : character == arabicDecimalPoint ? '.' : character);
        }

        return decimal.TryParse(plain.ToString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);
    }

    /// <summary>
    /// Writes a number in the form in which it can be read again.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <returns>The text, such as <c>0.5</c>.</returns>
    public static string Of(decimal number) => number.ToString("0.##########", CultureInfo.InvariantCulture);
}
