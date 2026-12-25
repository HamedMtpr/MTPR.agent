using System.Text.RegularExpressions;

namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// Reads the blocks of a formatted text line by line. Every line is one of a block that begins with a sign, or it goes on with the text
/// of the block before it, until an empty line ends that block. The line breaks of a text are kept, because a model that writes the lines
/// of a report below one another means them to stay so.
/// </summary>
internal sealed partial class BlockReader(string text)
{
    private const int tabWidth = 4;
    private const int highestLevel = 6;
    private const int shortestFence = 3;
    private const int shortestSeparator = 3;

    // An item that is indented less than this belongs to the list of the item before it: models do not always align the items of a list.
    private const int nestedIndentation = 2;

    private readonly string[] lines = text.ReplaceLineEndings("\n").Split('\n');
    private readonly List<FormattedBlock> blocks = [];

    // The indentations of the items that a line can still belong to, with the one of the innermost item on top.
    private readonly Stack<int> items = new();

    // The block whose text is still read, without its text, and the lines of its text.
    private readonly List<string> written = [];
    private FormattedBlock? open;
    private int position;

    /// <summary>
    /// Reads the text.
    /// </summary>
    /// <returns>The blocks.</returns>
    public IReadOnlyList<FormattedBlock> Read()
    {
        while (position < lines.Length)
        {
            var line = lines[position];

            if (string.IsNullOrWhiteSpace(line))
            {
                close();
                position++;
            }
            else if (!readCode(line) && !readTable(line))
            {
                readLine(line);
                position++;
            }
        }

        close();

        return blocks;
    }

    private static int indentationOf(string line) =>
        line.TakeWhile(char.IsWhiteSpace).Sum(space => space == '\t' ? tabWidth : 1);

    // The number of equal signs at the beginning of a text.
    private static int signsOf(string line, char sign) => line.TakeWhile(character => character == sign).Count();

    private static bool isRow(string line) => line.TrimStart().StartsWith('|');

    private static bool isDelimiter(string line) =>
        isRow(line) && line.Contains('-', StringComparison.Ordinal) && line.All(character => character is '|' or '-' or ':' || char.IsWhiteSpace(character));

    private static bool isSeparator(string line)
    {
        var signs = string.Concat(line.Where(character => !char.IsWhiteSpace(character)));

        return signs.Length >= shortestSeparator && signs[0] is '-' or '*' or '_' && signsOf(signs, signs[0]) == signs.Length;
    }

    private static FormattedRow rowOf(string line, bool isHeader)
    {
        List<IReadOnlyList<FormattedSpan>> cells = [];
        var row = line.Trim()[1..];
        var first = 0;
        var inCode = false;

        for (var index = 0; index < row.Length; index++)
        {
            if (row[index] == '`')
            {
                // A sign that nothing closes begins no code.
                inCode = !inCode && row.IndexOf('`', index + 1) > 0;
            }
            else if (row[index] == '|' && !inCode && (index == 0 || row[index - 1] != '\\'))
            {
                cells.Add(cellOf(row[first..index]));
                first = index + 1;
            }
        }

        // The last sign of a row closes its last cell. A row without it has one more cell.
        if (!string.IsNullOrWhiteSpace(row[first..]))
        {
            cells.Add(cellOf(row[first..]));
        }

        return new(cells, isHeader);
    }

    private static IReadOnlyList<FormattedSpan> cellOf(string cell) =>
        SpanReader.Read(cell.Trim().Replace("\\|", "|", StringComparison.Ordinal));

    [GeneratedRegex(@"^\s*(?<marker>[-*+]|\d{1,3}[.)])\s+(?<text>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex item();

    private bool readCode(string line)
    {
        var fence = line.TrimStart();
        var sign = fence[0];
        var length = signsOf(fence, sign);
        var language = fence[length..].Trim();

        if (sign is not ('`' or '~') || length < shortestFence || language.Contains('`', StringComparison.Ordinal))
        {
            return false;
        }

        close();

        // Code in a list is indented as the text of its item is, which is no part of the code.
        var indentation = line.Length - fence.Length;
        List<string> code = [];

        for (position++; position < lines.Length && !closes(lines[position].Trim()); position++)
        {
            var spaces = lines[position].TakeWhile(char.IsWhiteSpace).Count();

            code.Add(lines[position][Math.Min(spaces, indentation)..]);
        }

        // Code that is never closed goes on to the end of the text.
        position++;
        blocks.Add(new(FormattedBlockKind.Code, [new(string.Join('\n', code), FormattedStyles.Code)])
        {
            Level = levelOf(indentationOf(line)),
            Marker = language.Split(' ')[0],
        });

        return true;

        bool closes(string candidate) => signsOf(candidate, sign) == candidate.Length && candidate.Length >= length;
    }

    private bool readTable(string line)
    {
        if (!isRow(line) || position + 1 == lines.Length || !isDelimiter(lines[position + 1]))
        {
            return false;
        }

        close();

        List<FormattedRow> rows = [rowOf(line, isHeader: true)];

        for (position += 2; position < lines.Length && isRow(lines[position]); position++)
        {
            rows.Add(rowOf(lines[position], isHeader: false));
        }

        blocks.Add(new(FormattedBlockKind.Table, []) { Level = levelOf(indentationOf(line)), Rows = rows });

        return true;
    }

    private void readLine(string line)
    {
        var content = line.Trim();
        var level = signsOf(content, '#');

        if (level is > 0 and <= highestLevel && content.Length > level && char.IsWhiteSpace(content[level]))
        {
            items.Clear();
            begin(new(FormattedBlockKind.Heading, []) { Level = level }, content[level..].Trim());
            close();
        }
        else if (isSeparator(content))
        {
            items.Clear();
            close();
            blocks.Add(new(FormattedBlockKind.Separator, []));
        }
        else if (content[0] == '>')
        {
            readQuote(content.TrimStart('>', ' '), indentationOf(line));
        }
        else if (item().Match(line) is { Success: true } found)
        {
            begin(itemOf(found.Groups["marker"].Value, indentationOf(line)), found.Groups["text"].Value.TrimEnd());
        }
        else if (open is null or { Kind: FormattedBlockKind.Quote })
        {
            begin(new(FormattedBlockKind.Paragraph, []) { Level = levelOf(indentationOf(line)) }, content);
        }
        else
        {
            written.Add(content);
        }
    }

    private void readQuote(string content, int indentation)
    {
        if (content.Length == 0)
        {
            // An empty line in a quote separates its paragraphs, as it does everywhere.
            close();
        }
        else if (open is { Kind: FormattedBlockKind.Quote })
        {
            written.Add(content);
        }
        else
        {
            begin(new(FormattedBlockKind.Quote, []) { Level = levelOf(indentation) }, content);
        }
    }

    private FormattedBlock itemOf(string marker, int indentation)
    {
        while (items.TryPeek(out var inner) && inner > indentation)
        {
            items.Pop();
        }

        if (!items.TryPeek(out var current) || indentation >= current + nestedIndentation)
        {
            items.Push(indentation);
        }

        return new(FormattedBlockKind.ListItem, [])
        {
            Level = items.Count - 1,
            Marker = marker is "-" or "*" or "+" ? "\u2022" : marker,
        };
    }

    // A block that is indented more than an item belongs to the item, and a block that is not ends the list.
    private int levelOf(int indentation)
    {
        while (items.TryPeek(out var inner) && inner >= indentation)
        {
            items.Pop();
        }

        return items.Count;
    }

    private void begin(FormattedBlock block, string content)
    {
        close();
        open = block;
        written.Add(content);
    }

    private void close()
    {
        if (open is null)
        {
            return;
        }

        blocks.Add(open with { Spans = SpanReader.Read(string.Join('\n', written)) });
        open = null;
        written.Clear();
    }
}
