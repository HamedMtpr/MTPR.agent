using System.Globalization;
using System.Text;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Collects text up to a limit. Beyond the limit the beginning and the end are kept, because an output usually says
/// what it is about at its beginning and how it ended at its end, and a note says how much was removed in between.
/// </summary>
/// <param name="maxCharacters">The largest number of characters that are kept, or <see langword="null"/> to keep everything.</param>
internal sealed class BoundedOutput(int? maxCharacters)
{
    private readonly StringBuilder head = new();
    private readonly StringBuilder tail = new();
    private readonly int headLimit = (maxCharacters ?? int.MaxValue) / 2;
    private readonly int tailLimit = (maxCharacters ?? int.MaxValue) - ((maxCharacters ?? int.MaxValue) / 2);
    private long removed;

    /// <returns>The text when it is within the limit; otherwise its beginning, a note and its end.</returns>
    public static string Shorten(string text, int? maxCharacters)
    {
        if (maxCharacters is null || text.Length <= maxCharacters)
        {
            return text;
        }

        var output = new BoundedOutput(maxCharacters);

        output.Append(text);

        return output.ToString();
    }

    public void Append(ReadOnlySpan<char> text)
    {
        var kept = Math.Min(text.Length, headLimit - head.Length);

        head.Append(text[..kept]);
        tail.Append(text[kept..]);

        if (tail.Length > tailLimit)
        {
            var excess = tail.Length - tailLimit;

            removed += excess;
            tail.Remove(0, excess);
        }
    }

    public override string ToString()
    {
        if (removed == 0)
        {
            return string.Concat(head.ToString(), tail.ToString());
        }

        // Half of a character pair that was cut off from its other half would leave an invalid string.
        var start = head.Length > 0 && char.IsHighSurrogate(head[^1]) ? head.ToString(0, head.Length - 1) : head.ToString();
        var end = tail.Length > 0 && char.IsLowSurrogate(tail[0]) ? tail.ToString(1, tail.Length - 1) : tail.ToString();

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{start}{Environment.NewLine}[{removed} characters were removed here to keep the output within its limit.]{Environment.NewLine}{end}");
    }
}
