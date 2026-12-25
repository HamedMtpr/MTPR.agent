using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;

namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// Reads the words of a text that are set apart from the rest of it: code, bold and italic words, and the addresses of links. The agent writes
/// about code, in which the same signs have other meanings, so a sign counts only where it can have no other: in <c>src/*.cs</c>, in
/// <c>2*3*4</c> and in <c>snake_case</c> it stays what it is.
/// </summary>
internal sealed partial class SpanReader
{
    // A line that is longer than any that somebody writes by hand is shown as it is. To look for the end of every sign in it would take long.
    private const int longestLine = 10_000;
    private const int bold = 2;
    private const int boldAndItalic = 3;

    private static readonly SearchValues<char> signs = SearchValues.Create("\\`*_[!");

    private readonly List<FormattedSpan> spans = [];
    private readonly StringBuilder written = new();
    private FormattedStyles current;

    private SpanReader()
    {
    }

    /// <summary>
    /// Reads the text of a block. A sign and the one that closes it stand on one line.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The parts of the text, each in one style.</returns>
    public static IReadOnlyList<FormattedSpan> Read(string text)
    {
        SpanReader reader = new();
        var isFirst = true;

        foreach (var line in text.Split('\n'))
        {
            if (!isFirst)
            {
                reader.append("\n", FormattedStyles.None);
            }

            if (line.Length > longestLine)
            {
                reader.append(line, FormattedStyles.None);
            }
            else
            {
                reader.readLine(line, FormattedStyles.None);
            }

            isFirst = false;
        }

        reader.flush();

        return reader.spans;
    }

    private static int lengthOfRun(string line, int position)
    {
        var end = position + 1;

        while (end < line.Length && line[end] == line[position])
        {
            end++;
        }

        return end - position;
    }

    // The position of the signs that close code: as many as the ones that opened it.
    private static int endOfCode(string line, int position, int length)
    {
        for (var start = line.IndexOf('`', position); start >= 0; start = line.IndexOf('`', position))
        {
            var found = lengthOfRun(line, start);

            if (found == length)
            {
                return start;
            }

            position = start + found;
        }

        return -1;
    }

    private static bool isWord(string line, int position) => position >= 0 && position < line.Length && char.IsLetterOrDigit(line[position]);

    // Whether signs begin words that are set apart. Two stars do so before anything but a path. A single star does so only before a word,
    // and not after one, because it also stands for any name and for a product.
    private static bool opens(string line, int position, int length)
    {
        var next = position + length;

        if (next == line.Length || char.IsWhiteSpace(line[next]) || (line[position] == '_' && isWord(line, position - 1)))
        {
            return false;
        }

        return length >= bold
            ? line[next] != '/'
            : (isWord(line, next) || line[next] is '`' or '*' or '_' or '"' or '(' or '[')
                && !isWord(line, position - 1)
                && (position == 0 || line[position - 1] is not ('/' or '\\' or '.'));
    }

    private static bool closes(string line, int position, int found, int length)
    {
        // One sign inside two, and two inside one, are the ones of other words. Three close both.
        if ((found != length && found < boldAndItalic) || char.IsWhiteSpace(line[position - 1]))
        {
            return false;
        }

        return (length >= bold && line[position] == '*') || !isWord(line, position + found);
    }

    // The position of the signs that end the words which begin at the position; negative when nothing ends them.
    private static int endOfWords(string line, int position, char sign, int length)
    {
        while (position < line.Length)
        {
            if (line[position] == '\\')
            {
                position += 2;

                continue;
            }

            var found = lengthOfRun(line, position);

            if (line[position] == sign && closes(line, position, found, length))
            {
                return position + found - length;
            }

            var code = line[position] == '`' ? endOfCode(line, position + found, found) : -1;

            position = code < 0 ? position + found : code + found;
        }

        return -1;
    }

    [GeneratedRegex(@"\G!?\[(?<text>[^\[\]]+)\]\((?<address>[^\s()]+)(?:\s+""[^""]*"")?\)", RegexOptions.CultureInvariant)]
    private static partial Regex link();

    private void readLine(string line, FormattedStyles styles)
    {
        var position = 0;

        while (position < line.Length)
        {
            position = line[position] switch
            {
                '\\' => readEscape(line, position, styles),
                '`' => readCode(line, position, styles),
                '*' or '_' => readWords(line, position, styles),
                '[' or '!' => readLink(line, position, styles),
                _ => readPlain(line, position, styles),
            };
        }
    }

    private int readPlain(string line, int position, FormattedStyles styles)
    {
        var next = line.AsSpan(position).IndexOfAny(signs);
        var end = next < 0 ? line.Length : position + next;

        append(line[position..end], styles);

        return end;
    }

    // Only the signs that this reader knows can be escaped, so that the path of a file on Windows keeps its separators.
    private int readEscape(string line, int position, FormattedStyles styles)
    {
        var next = position + 1;

        if (next < line.Length && line[next] is '\\' or '`' or '*' or '_' or '[' or ']' or '#' or '>' or '|')
        {
            append(line[next].ToString(), styles);

            return next + 1;
        }

        append("\\", styles);

        return next;
    }

    private int readCode(string line, int position, FormattedStyles styles)
    {
        var length = lengthOfRun(line, position);
        var start = position + length;
        var end = endOfCode(line, start, length);

        if (end < 0)
        {
            append(line[position..start], styles);

            return start;
        }

        var code = line[start..end];

        // One space on each side separates the signs from code that begins or ends with such a sign itself.
        if (code.StartsWith(' ') && code.EndsWith(' ') && !string.IsNullOrWhiteSpace(code))
        {
            code = code[1..^1];
        }

        append(code, styles | FormattedStyles.Code);

        return end + length;
    }

    private int readWords(string line, int position, FormattedStyles styles)
    {
        var length = lengthOfRun(line, position);
        var start = position + length;
        var end = length <= boldAndItalic && opens(line, position, length) ? endOfWords(line, start, line[position], length) : -1;

        if (end < 0)
        {
            append(line[position..start], styles);

            return start;
        }

        readLine(
            line[start..end],
            styles | length switch
            {
                1 => FormattedStyles.Italic,
                bold => FormattedStyles.Bold,
                _ => FormattedStyles.Bold | FormattedStyles.Italic,
            });

        return end + length;
    }

    // The text of a link stays, and its address follows it, because the user is to see where a link goes before it is opened.
    private int readLink(string line, int position, FormattedStyles styles)
    {
        var found = link().Match(line, position);

        if (!found.Success)
        {
            append(line[position].ToString(), styles);

            return position + 1;
        }

        var name = found.Groups["text"].Value;
        var address = found.Groups["address"].Value;

        readLine(name, styles);

        if (name != address)
        {
            append($" ({address})", styles);
        }

        return position + found.Length;
    }

    // Parts of one style that follow each other are one part.
    private void append(string part, FormattedStyles styles)
    {
        if (styles != current)
        {
            flush();
            current = styles;
        }

        written.Append(part);
    }

    private void flush()
    {
        if (written.Length > 0)
        {
            spans.Add(new(written.ToString(), current));
            written.Clear();
        }
    }
}
