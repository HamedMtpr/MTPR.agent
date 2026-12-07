using System.Text;
using System.Text.RegularExpressions;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Splits a Markdown file into its sections. A section is the text below a heading up to the next heading of any level,
/// and it is titled with all headings that lead to it.
/// </summary>
internal static partial class MarkdownSectionParser
{
    private const string introductionTitle = "Introduction";
    private const string titleSeparator = " > ";

    public static IReadOnlyList<DocumentSection> Parse(string path, string text)
    {
        List<DocumentSection> sections = [];
        List<(int Level, string Title)> headings = [];
        var content = new StringBuilder();
        var title = introductionTitle;
        var start = 1;
        var number = 0;
        var insideCode = false;

        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            number++;
            insideCode ^= codeFence().IsMatch(line);

            // A line that starts with '#' inside a code block is code, not a heading.
            var heading = insideCode ? Match.Empty : headingLine().Match(line);

            if (!heading.Success)
            {
                content.Append(line).Append('\n');
                continue;
            }

            addSection(sections, path, title, start, content);

            var level = heading.Groups[1].Length;

            headings.RemoveAll(entry => entry.Level >= level);
            headings.Add((level, heading.Groups[2].Value));
            title = string.Join(titleSeparator, headings.Select(entry => entry.Title));
            start = number;
        }

        addSection(sections, path, title, start, content);

        return sections;
    }

    // A heading without text below it adds no section, but it remains part of the titles of its subsections.
    private static void addSection(List<DocumentSection> sections, string path, string title, int line, StringBuilder content)
    {
        var body = content.ToString().Trim();

        content.Clear();

        if (body.Length > 0)
        {
            sections.Add(new(path, title, line, body));
        }
    }

    [GeneratedRegex(@"^ {0,3}(#{1,6})[ \t]+(.+?)(?:[ \t]+#+)?[ \t]*$")]
    private static partial Regex headingLine();

    [GeneratedRegex(@"^\s*(?:```|~~~)")]
    private static partial Regex codeFence();
}
