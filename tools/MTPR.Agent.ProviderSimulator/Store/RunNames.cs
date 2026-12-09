using System.Globalization;

namespace MTPR.Agent.ProviderSimulator.Store;

/// <summary>
/// The names of runs. A name is part of an address and of a file name, so it is made of plain characters.
/// </summary>
internal static class RunNames
{
    private const int longestName = 100;

    /// <returns>Whether the name starts with a letter or a digit and consists of letters, digits, dots, underscores and hyphens.</returns>
    public static bool IsValid(string name) =>
        name.Length is > 0 and <= longestName
        && char.IsAsciiLetterOrDigit(name[0])
        && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-');

    /// <returns>The name of a run that starts at the given time and got no name.</returns>
    public static string At(DateTimeOffset time) =>
        "run-" + time.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
}
