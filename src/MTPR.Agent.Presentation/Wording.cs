using System.Globalization;
using System.Text;

namespace MTPR.Agent.Presentation;

/// <summary>
/// Turns the names and the values of the protocol into words for the user.
/// </summary>
internal static class Wording
{
    private const int longestLine = 120;

    private static readonly decimal smallestCost = 0.0001m;

    /// <summary>
    /// Turns a name of the protocol into words, such as <c>resourceLimitReached</c> into <c>Resource limit reached</c>.
    /// </summary>
    /// <param name="name">The name, in camel case.</param>
    /// <returns>The words.</returns>
    public static string Words(string name)
    {
        StringBuilder words = new();

        foreach (var character in name)
        {
            if (words.Length == 0)
            {
                words.Append(char.ToUpperInvariant(character));
            }
            else if (char.IsUpper(character))
            {
                words.Append(' ').Append(char.ToLowerInvariant(character));
            }
            else
            {
                words.Append(character);
            }
        }

        return words.ToString();
    }

    /// <summary>
    /// Turns the name of a tool into words, such as <c>run_tests</c> into <c>Run tests</c>.
    /// </summary>
    /// <param name="tool">The name of the tool, whose words are separated by underscores.</param>
    /// <returns>The words.</returns>
    public static string NameOf(string tool)
    {
        var words = string.Join(' ', tool.Split('_', StringSplitOptions.RemoveEmptyEntries));

        return words.Length == 0 ? tool : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>
    /// Takes the first line of a text that says something, for a place that has room for one line.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The line, cut when it is long; empty when the text says nothing.</returns>
    public static string FirstLine(string text)
    {
        var line = text.ReplaceLineEndings("\n").Split('\n').Select(part => part.Trim()).FirstOrDefault(part => part.Length > 0) ?? string.Empty;

        return Cut(line, longestLine);
    }

    /// <summary>
    /// Cuts a text that is too long for its place, and shows that it is cut.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="longest">The most characters of the text that are kept.</param>
    /// <returns>The text, or its beginning.</returns>
    public static string Cut(string text, int longest)
    {
        if (text.Length <= longest)
        {
            return text;
        }

        // The two halves of a character that takes two places are not separated.
        return text[..(char.IsHighSurrogate(text[longest - 1]) ? longest - 1 : longest)] + "...";
    }

    /// <summary>
    /// Writes a moment as a time of the day of the user.
    /// </summary>
    /// <param name="moment">The moment.</param>
    /// <returns>The time, such as <c>14:05:09</c>.</returns>
    public static string TimeOf(DateTimeOffset moment) => moment.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>
    /// Writes how long something took, such as <c>2.4 s</c> or <c>3 min 5 s</c>.
    /// </summary>
    /// <param name="duration">The time that it took.</param>
    /// <returns>The words.</returns>
    public static string DurationOf(TimeSpan duration) =>
        duration < TimeSpan.FromMinutes(1)
            ? string.Create(CultureInfo.InvariantCulture, $"{duration.TotalSeconds:0.0} s")
            : string.Create(CultureInfo.InvariantCulture, $"{(long)duration.TotalMinutes} min {duration.Seconds} s");

    /// <summary>
    /// Writes a cost, such as <c>0.0123 USD</c>.
    /// </summary>
    /// <param name="cost">The cost.</param>
    /// <param name="currency">The currency.</param>
    /// <returns>The words.</returns>
    public static string CostOf(decimal cost, string currency) =>
        cost > 0 && cost < smallestCost
            ? string.Create(CultureInfo.InvariantCulture, $"less than {smallestCost} {currency}")
            : string.Create(CultureInfo.InvariantCulture, $"{cost:0.####} {currency}");

    /// <summary>
    /// Writes a number of things with their name, such as <c>1 tool call</c> and <c>2 tool calls</c>.
    /// </summary>
    /// <param name="count">The number.</param>
    /// <param name="thing">The name of one thing.</param>
    /// <returns>The words.</returns>
    public static string Count(long count, string thing) =>
        string.Create(CultureInfo.InvariantCulture, $"{count:N0} {thing}{(count == 1 ? string.Empty : "s")}");
}
