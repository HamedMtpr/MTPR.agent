using System.Globalization;
using System.Text;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// The difference between two versions of a text, as a person reads it before approving a change.
/// </summary>
/// <param name="Text">
/// The hunks in the unified form, empty when the versions are the same. A line that starts with <c>\</c> is a remark and belongs to neither version.
/// </param>
/// <param name="AddedLines">Number of lines added.</param>
/// <param name="DeletedLines">Number of lines deleted.</param>
internal sealed record TextDifference(string Text, int AddedLines, int DeletedLines)
{
    // The unchanged lines around a change show where it is.
    private const int contextLines = 3;

    // The time and the memory of the search grow with the square of the differences. Beyond this number everything between the first and the last
    // difference is shown as replaced: that is still a true difference, but not the shortest one.
    private const int maxDifferences = 1_000;

    /// <summary>
    /// Compares two versions of a text line by line. A line whose ending alone differs is no changed line; a remark counts such lines.
    /// </summary>
    public static TextDifference Between(string before, string after)
    {
        var oldLines = linesOf(before);
        var newLines = linesOf(after);
        var deleted = new bool[oldLines.Count];
        var added = new bool[newLines.Count];

        mark(oldLines, newLines, deleted, added);

        var (blocks, changedEndings) = blocksOf(oldLines, newLines, deleted, added);
        List<string> text = [];

        if (changedEndings > 0)
        {
            // It comes first, so that it is not lost when a long difference is cut.
            text.Add(string.Create(CultureInfo.InvariantCulture, $"\\ The line endings of {changedEndings} line(s) change."));
        }

        foreach (var hunk in hunksOf(blocks))
        {
            text.AddRange(describe(hunk, oldLines, newLines));
        }

        return new(string.Join('\n', text), blocks.Sum(block => block.NewCount), blocks.Sum(block => block.OldCount));
    }

    private static List<Line> linesOf(string text)
    {
        List<Line> lines = [];
        var start = 0;

        while (start < text.Length)
        {
            var end = text.IndexOf('\n', start);

            if (end < 0)
            {
                lines.Add(new(text[start..], string.Empty));
                break;
            }

            var windows = end > start && text[end - 1] == '\r';

            lines.Add(new(text[start..(windows ? end - 1 : end)], windows ? "\r\n" : "\n"));
            start = end + 1;
        }

        return lines;
    }

    // Marks the lines that only one version has.
    private static void mark(List<Line> oldLines, List<Line> newLines, bool[] deleted, bool[] added)
    {
        var shorter = Math.Min(oldLines.Count, newLines.Count);
        var start = 0;
        var end = 0;

        while (start < shorter && oldLines[start].Text == newLines[start].Text)
        {
            start++;
        }

        while (end < shorter - start && oldLines[^(end + 1)].Text == newLines[^(end + 1)].Text)
        {
            end++;
        }

        string[] before = [.. oldLines[start..^end].Select(line => line.Text)];
        string[] after = [.. newLines[start..^end].Select(line => line.Text)];

        if (search(before, after) is not { } rounds)
        {
            deleted.AsSpan(start, before.Length).Fill(true);
            added.AsSpan(start, after.Length).Fill(true);
            return;
        }

        var diagonal = before.Length - after.Length;

        // The way back from the end: every round says where the last step of the shortest difference came from.
        for (var differences = rounds.Count; differences > 0; differences--)
        {
            var furthest = rounds[differences - 1];
            var center = differences - 1;
            var adds = addsLine(furthest, center, diagonal, differences);

            diagonal += adds ? 1 : -1;

            var position = furthest[center + diagonal];

            if (adds)
            {
                added[start + position - diagonal] = true;
            }
            else
            {
                deleted[start + position] = true;
            }
        }
    }

    /// <summary>
    /// Searches for the shortest difference, after Myers: An O(ND) Difference Algorithm and Its Variations, 1986.
    /// A diagonal is the number of lines taken from the old version minus the number taken from the new one.
    /// </summary>
    /// <returns>
    /// How far every diagonal was reached with 0, 1, 2 and more differences, up to the number before the one that reached the end of both versions;
    /// <see langword="null"/> when the versions differ in too many lines.
    /// </returns>
    private static List<int[]>? search(string[] before, string[] after)
    {
        var limit = Math.Min(before.Length + after.Length, maxDifferences);
        var center = limit + 1;
        var furthest = new int[(2 * limit) + 3];
        List<int[]> rounds = [];

        for (var differences = 0; differences <= limit; differences++)
        {
            for (var diagonal = -differences; diagonal <= differences; diagonal += 2)
            {
                var position = addsLine(furthest, center, diagonal, differences)
                    ? furthest[center + diagonal + 1]
                    : furthest[center + diagonal - 1] + 1;

                while (position < before.Length && position - diagonal < after.Length && before[position] == after[position - diagonal])
                {
                    position++;
                }

                furthest[center + diagonal] = position;

                if (position >= before.Length && position - diagonal >= after.Length)
                {
                    return rounds;
                }
            }

            rounds.Add(furthest[(center - differences)..(center + differences + 1)]);
        }

        return null;
    }

    // Whether the way that comes furthest on a diagonal adds a line in its last step; otherwise it deletes one.
    private static bool addsLine(int[] furthest, int center, int diagonal, int differences) =>
        diagonal == -differences
        || (diagonal != differences && furthest[center + diagonal - 1] < furthest[center + diagonal + 1]);

    private static (List<Block> Blocks, int ChangedEndings) blocksOf(List<Line> oldLines, List<Line> newLines, bool[] deleted, bool[] added)
    {
        List<Block> blocks = [];
        var changedEndings = 0;
        var oldLine = 0;
        var newLine = 0;

        while (oldLine < oldLines.Count || newLine < newLines.Count)
        {
            var (oldStart, newStart) = (oldLine, newLine);

            while (oldLine < oldLines.Count && deleted[oldLine])
            {
                oldLine++;
            }

            while (newLine < newLines.Count && added[newLine])
            {
                newLine++;
            }

            if (oldLine > oldStart || newLine > newStart)
            {
                blocks.Add(new(oldStart, oldLine - oldStart, newStart, newLine - newStart));
                continue;
            }

            if (oldLines[oldLine].Ending != newLines[newLine].Ending)
            {
                changedEndings++;
            }

            oldLine++;
            newLine++;
        }

        return (blocks, changedEndings);
    }

    // Changes whose surrounding lines touch each other are shown together.
    private static List<List<Block>> hunksOf(List<Block> blocks)
    {
        List<List<Block>> hunks = [];

        foreach (var block in blocks)
        {
            if (hunks.Count > 0 && block.OldStart - hunks[^1][^1].OldEnd <= 2 * contextLines)
            {
                hunks[^1].Add(block);
            }
            else
            {
                hunks.Add([block]);
            }
        }

        return hunks;
    }

    private static IEnumerable<string> describe(List<Block> hunk, List<Line> oldLines, List<Line> newLines)
    {
        var leading = Math.Min(contextLines, hunk[0].OldStart);
        var trailing = Math.Min(contextLines, oldLines.Count - hunk[^1].OldEnd);
        var oldStart = hunk[0].OldStart - leading;
        var newStart = hunk[0].NewStart - leading;
        var oldCount = hunk[^1].OldEnd + trailing - oldStart;
        var newCount = hunk[^1].NewEnd + trailing - newStart;
        var unchanged = oldStart;

        yield return $"@@ -{rangeOf(oldStart, oldCount)} +{rangeOf(newStart, newCount)} @@";

        foreach (var block in hunk)
        {
            foreach (var line in oldLines[unchanged..block.OldStart])
            {
                yield return $" {visible(line.Text)}";
            }

            foreach (var line in oldLines[block.OldStart..block.OldEnd])
            {
                yield return $"-{visible(line.Text)}";
            }

            foreach (var line in newLines[block.NewStart..block.NewEnd])
            {
                yield return $"+{visible(line.Text)}";
            }

            unchanged = block.OldEnd;
        }

        foreach (var line in oldLines[unchanged..(unchanged + trailing)])
        {
            yield return $" {visible(line.Text)}";
        }
    }

    // The unified form counts lines from 1, and names the line before a range that has none.
    private static string rangeOf(int start, int count) =>
        string.Create(CultureInfo.InvariantCulture, $"{(count == 0 ? start : start + 1)},{count}");

    // A character that a screen does not show, or that changes the order of the characters around it, could make a line look like another one
    // than the one that is approved. It is written as its number.
    private static string visible(string line)
    {
        if (!line.EnumerateRunes().Any(isHidden))
        {
            return line;
        }

        var builder = new StringBuilder();

        foreach (var rune in line.EnumerateRunes())
        {
            builder.Append(isHidden(rune) ? string.Create(CultureInfo.InvariantCulture, $"<U+{rune.Value:X4}>") : rune.ToString());
        }

        return builder.ToString();
    }

    // Persian and Arabic text needs its joiners and direction marks, and the blocks of its letters hold signs of the same category that are seen.
    private static bool isHidden(Rune rune) =>
        Rune.GetUnicodeCategory(rune) switch
        {
            UnicodeCategory.Control => rune.Value != '\t',
            UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator => true,
            UnicodeCategory.Format => rune.Value is not ((>= 0x0600 and <= 0x08FF) or (>= 0x200C and <= 0x200F)),
            _ => false,
        };

    private readonly record struct Line(string Text, string Ending);

    // A run of lines that were deleted and added at one place.
    private readonly record struct Block(int OldStart, int OldCount, int NewStart, int NewCount)
    {
        public int OldEnd => OldStart + OldCount;

        public int NewEnd => NewStart + NewCount;
    }
}
