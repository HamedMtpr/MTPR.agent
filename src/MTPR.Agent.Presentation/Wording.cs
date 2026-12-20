using System.Globalization;
using System.Text;

namespace MTPR.Agent.Presentation;

/// <summary>
/// Turns the names and the values of the protocol into words for the user.
/// </summary>
internal static class Wording
{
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
    /// Writes a moment as a time of the day of the user.
    /// </summary>
    /// <param name="moment">The moment.</param>
    /// <returns>The time, such as <c>14:05:09</c>.</returns>
    public static string TimeOf(DateTimeOffset moment) => moment.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>
    /// Writes a number of things with their name, such as <c>1 tool call</c> and <c>2 tool calls</c>.
    /// </summary>
    /// <param name="count">The number.</param>
    /// <param name="thing">The name of one thing.</param>
    /// <returns>The words.</returns>
    public static string Count(long count, string thing) =>
        string.Create(CultureInfo.InvariantCulture, $"{count:N0} {thing}{(count == 1 ? string.Empty : "s")}");
}
