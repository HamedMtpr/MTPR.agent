using System.Globalization;
using System.Text.RegularExpressions;

namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// Reads the difference between two versions of a file, in the form in which the agent and Git write it.
/// </summary>
public static partial class DifferenceText
{
    private const string beginningInGit = "diff --git ";

    /// <summary>
    /// Tells whether a text, such as the result of a tool, holds the difference of files in the form of Git.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when a line of the text begins the difference of a file.</returns>
    public static bool IsIn(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.StartsWith(beginningInGit, StringComparison.Ordinal) || text.Contains("\n" + beginningInGit, StringComparison.Ordinal);
    }

    /// <summary>
    /// Reads a difference.
    /// </summary>
    /// <param name="difference">The difference. It can be the one of several files, each with the lines that Git writes before it.</param>
    /// <returns>The lines of the difference, with their numbers in the file.</returns>
    public static IReadOnlyList<DifferenceLine> Parse(string difference)
    {
        ArgumentNullException.ThrowIfNull(difference);

        List<DifferenceLine> lines = [];
        var before = 0;
        var after = 0;

        // How many lines of each version the part has left. The lines before a part look like changes as well, such as those with the names
        // of the files, so only what the beginning of the part counted is one.
        var leftBefore = 0;
        var leftAfter = 0;

        foreach (var line in difference.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n'))
        {
            if (section().Match(line) is { Success: true } found)
            {
                before = numberOf(found.Groups["before"]);
                after = numberOf(found.Groups["after"]);
                leftBefore = numberOf(found.Groups["old"]);
                leftAfter = numberOf(found.Groups["new"]);
                lines.Add(new(DifferenceLineKind.Section, null, null, line));
            }
            else if (leftAfter > 0 && line.StartsWith('+'))
            {
                lines.Add(new(DifferenceLineKind.Added, null, after, line[1..]));
                after++;
                leftAfter--;
            }
            else if (leftBefore > 0 && line.StartsWith('-'))
            {
                lines.Add(new(DifferenceLineKind.Deleted, before, null, line[1..]));
                before++;
                leftBefore--;
            }
            else if (leftBefore > 0 && leftAfter > 0 && (line.Length == 0 || line[0] == ' '))
            {
                // An empty line can have lost the space before it on its way.
                lines.Add(new(DifferenceLineKind.Unchanged, before, after, line.Length == 0 ? line : line[1..]));
                before++;
                after++;
                leftBefore--;
                leftAfter--;
            }
            else
            {
                lines.Add(new(DifferenceLineKind.Remark, null, null, line.StartsWith("\\ ", StringComparison.Ordinal) ? line[2..] : line));
            }
        }

        return lines;
    }

    // A part of one line is written without the number of its lines.
    private static int numberOf(Group group) => group.Success ? int.Parse(group.Value, CultureInfo.InvariantCulture) : 1;

    [GeneratedRegex(@"^@@ -(?<before>[0-9]{1,9})(?:,(?<old>[0-9]{1,9}))? \+(?<after>[0-9]{1,9})(?:,(?<new>[0-9]{1,9}))? @@", RegexOptions.CultureInvariant)]
    private static partial Regex section();
}
