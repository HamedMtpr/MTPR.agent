using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using MTPR.Agent.Presentation.Formatting;
using FormattedText = MTPR.Agent.Presentation.Formatting.FormattedText;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// Shows a formatted text, such as the answer of the agent, each of its blocks in the form that suits it. The blocks of a text that is read
/// from right to left stand on the right side, and code in it stays as it is. The text of a block can be selected and copied.
/// </summary>
public sealed class FormattedTextView : StackPanel
{
    /// <summary>
    /// The property of <see cref="Blocks"/>.
    /// </summary>
    public static readonly StyledProperty<IReadOnlyList<FormattedBlock>?> BlocksProperty =
        AvaloniaProperty.Register<FormattedTextView, IReadOnlyList<FormattedBlock>?>(nameof(Blocks));

    private const double indentation = 20;
    private const double largeGap = 8;
    private const double smallGap = 3;

    // A column of a table is as wide as its longest text asks for, within these numbers of characters. The width of a character is the one of
    // the wide ones, so that a short text stays on one line.
    private const int narrowestColumn = 4;
    private const int widestColumn = 60;
    private const double characterWidth = 9;
    private const double cellPadding = 16;

    private static readonly double[] headingSizes = [20, 17, 15];

    /// <summary>
    /// Gets or sets the blocks of the text.
    /// </summary>
    public IReadOnlyList<FormattedBlock>? Blocks
    {
        get => GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    /// <summary>
    /// Shows the blocks that the view was given.
    /// </summary>
    /// <param name="change">The change of a property of the view.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);

        base.OnPropertyChanged(change);

        if (change.Property == BlocksProperty)
        {
            show(Blocks ?? []);
        }
    }

    private void show(IReadOnlyList<FormattedBlock> blocks)
    {
        var isRightToLeft = FormattedText.IsRightToLeft(blocks);

        FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Children.Clear();

        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            var control = controlOf(block, isRightToLeft);

            // The items of a list belong together, and everything else stands apart. The margin is on the side on which the text begins.
            var gap = index == 0 ? 0 : block.Kind == FormattedBlockKind.ListItem && blocks[index - 1].Kind == FormattedBlockKind.ListItem ? smallGap : largeGap;

            control.Margin = new(block.Kind == FormattedBlockKind.Heading ? 0 : block.Level * indentation, gap, 0, 0);
            Children.Add(control);
        }
    }

    private static Control controlOf(FormattedBlock block, bool isRightToLeft) =>
        block.Kind switch
        {
            FormattedBlockKind.Heading => headingOf(block, isRightToLeft),
            FormattedBlockKind.ListItem => itemOf(block, isRightToLeft),
            FormattedBlockKind.Quote => new Border { Classes = { "quote" }, Child = textOf(block.Spans, block.IsRightToLeft, isRightToLeft) },
            FormattedBlockKind.Code => codeOf(block),
            FormattedBlockKind.Table => tableOf(block, isRightToLeft),
            FormattedBlockKind.Separator => new Border { Classes = { "separator" } },
            _ => textOf(block.Spans, block.IsRightToLeft, isRightToLeft),
        };

    private static SelectableTextBlock headingOf(FormattedBlock block, bool isRightToLeft)
    {
        var heading = textOf(block.Spans, block.IsRightToLeft, isRightToLeft);

        heading.FontWeight = FontWeight.SemiBold;
        heading.FontSize = headingSizes[Math.Clamp(block.Level, 1, headingSizes.Length) - 1];

        return heading;
    }

    private static Grid itemOf(FormattedBlock block, bool isRightToLeft)
    {
        TextBlock marker = new() { Text = block.Marker, MinWidth = 14 };
        var words = textOf(block.Spans, block.IsRightToLeft, isRightToLeft);

        Grid.SetColumn(words, 1);

        return new() { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 6, Children = { marker, words } };
    }

    // Code is read from left to right in every language. A long line is not broken, because where it ends says something.
    private static Border codeOf(FormattedBlock block)
    {
        SelectableTextBlock code = new() { Text = block.Text, Classes = { "code" }, Margin = new(10, 8) };
        ScrollViewer lines = new() { Content = code, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        StackPanel content = new();

        if (block.Marker.Length > 0)
        {
            content.Children.Add(new TextBlock { Text = block.Marker, Classes = { "muted" }, FontSize = 11, Margin = new(10, 6, 10, 0) });
        }

        content.Children.Add(lines);

        return new() { Classes = { "lines" }, FlowDirection = FlowDirection.LeftToRight, Child = content };
    }

    private static Grid tableOf(FormattedBlock block, bool isRightToLeft)
    {
        Grid table = new();
        var width = 0.0;

        for (var column = 0; column < block.Rows.Max(row => row.Cells.Count); column++)
        {
            var longest = block.Rows.Where(row => column < row.Cells.Count).Max(row => row.Cells[column].Sum(span => span.Text.Length));
            var share = (Math.Clamp(longest, narrowestColumn, widestColumn) * characterWidth) + cellPadding;

            table.ColumnDefinitions.Add(new(share, GridUnitType.Star));
            width += share;
        }

        for (var row = 0; row < block.Rows.Count; row++)
        {
            table.RowDefinitions.Add(new(GridLength.Auto));

            for (var column = 0; column < block.Rows[row].Cells.Count; column++)
            {
                table.Children.Add(cellOf(block.Rows[row], row, column, isRightToLeft));
            }
        }

        // The table takes the width that it needs and not the one that there is. The second column takes the rest.
        return new() { ColumnDefinitions = [new(1000, GridUnitType.Star) { MaxWidth = width }, new(1, GridUnitType.Star)], Children = { table } };
    }

    private static Border cellOf(FormattedRow row, int rowNumber, int column, bool isRightToLeft)
    {
        var spans = row.Cells[column];
        var words = textOf(spans, new FormattedBlock(FormattedBlockKind.Paragraph, spans).IsRightToLeft, isRightToLeft);
        Border cell = new() { Classes = { "cell" }, Child = words };

        if (row.IsHeader)
        {
            words.FontWeight = FontWeight.SemiBold;
        }

        Grid.SetRow(cell, rowNumber);
        Grid.SetColumn(cell, column);

        return cell;
    }

    // Each text is read in its own direction, and all of them stand on the side of the whole text.
    private static SelectableTextBlock textOf(IReadOnlyList<FormattedSpan> spans, bool isRightToLeft, bool standsOnTheRight)
    {
        SelectableTextBlock words = new()
        {
            TextWrapping = TextWrapping.Wrap,
            Classes = { isRightToLeft ? "rtl" : "ltr" },
            TextAlignment = isRightToLeft == standsOnTheRight ? TextAlignment.Start : TextAlignment.End,
        };

        words.Inlines!.AddRange(spans.Select(span => runOf(span, isRightToLeft)));

        return words;
    }

    private static Run runOf(FormattedSpan span, bool isRightToLeft)
    {
        var isCode = span.Styles.HasFlag(FormattedStyles.Code);
        Run run = new((isRightToLeft, isCode) switch
        {
            (false, _) => span.Text,
            (true, true) => ReadingDirection.KeepCode(span.Text),
            _ => ReadingDirection.KeepSigns(span.Text),
        });

        if (isCode)
        {
            run.Classes.Add("code");
        }

        if (span.Styles.HasFlag(FormattedStyles.Bold))
        {
            run.FontWeight = FontWeight.SemiBold;
        }

        if (span.Styles.HasFlag(FormattedStyles.Italic))
        {
            run.FontStyle = FontStyle.Italic;
        }

        return run;
    }
}
