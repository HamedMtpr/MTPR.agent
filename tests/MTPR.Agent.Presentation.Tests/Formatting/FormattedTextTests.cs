using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Tests.Formatting;

public sealed class FormattedTextTests
{
    private const FormattedStyles bold = FormattedStyles.Bold;
    private const FormattedStyles italic = FormattedStyles.Italic;
    private const FormattedStyles code = FormattedStyles.Code;

    [Fact]
    public void Parse_Should_ReadTheBlocksOfAnAnswer()
    {
        const string answer = """
            ## What the sample does

            The class **Greeter** greets people.
            It has `one` method.

            1. It reads the name.
               The name can be empty.
            2. It writes the greeting:
               - in English
               * in Persian
               + in German

            ```csharp
            public string Greet() =>
                "Hello";
            ```

            ---

            > A quoted line
            > and another one.

            | Name | Meaning |
            |---|:---:|
            | `a|b` | either |
            | c \| d |

            Done.
            """;

        var blocks = FormattedText.Parse(answer);

        blocks.Select(block => (block.Kind, block.Level, block.Marker, block.Text)).Should().Equal(
            (FormattedBlockKind.Heading, 2, "", "What the sample does"),
            (FormattedBlockKind.Paragraph, 0, "", "The class Greeter greets people.\nIt has one method."),
            (FormattedBlockKind.ListItem, 0, "1.", "It reads the name.\nThe name can be empty."),
            (FormattedBlockKind.ListItem, 0, "2.", "It writes the greeting:"),
            (FormattedBlockKind.ListItem, 1, "\u2022", "in English"),
            (FormattedBlockKind.ListItem, 1, "\u2022", "in Persian"),
            (FormattedBlockKind.ListItem, 1, "\u2022", "in German"),
            (FormattedBlockKind.Code, 0, "csharp", "public string Greet() =>\n    \"Hello\";"),
            (FormattedBlockKind.Separator, 0, "", ""),
            (FormattedBlockKind.Quote, 0, "", "A quoted line\nand another one."),
            (FormattedBlockKind.Table, 0, "", ""),
            (FormattedBlockKind.Paragraph, 0, "", "Done."));
        blocks[1].Spans.Should().Equal(
            new("The class "), new("Greeter", bold), new(" greets people.\nIt has "), new("one", code), new(" method."));
        blocks[10].Rows.Select(row => (row.IsHeader, string.Join(" / ", row.Cells.Select(cell => string.Concat(cell.Select(span => span.Text)))))).Should().Equal(
            (true, "Name / Meaning"), (false, "a|b / either"), (false, "c | d"));
        blocks[10].Rows[1].Cells[0].Should().Equal(new FormattedSpan("a|b", code));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n\t\n")]
    public void Parse_Should_FindNothingInATextThatSaysNothing(string text) => FormattedText.Parse(text).Should().BeEmpty();

    [Theory]
    [InlineData("#hashtag")]
    [InlineData("#")]
    [InlineData("####### seven signs")]
    [InlineData("-no item")]
    [InlineData("1234. no item")]
    [InlineData("--")]
    [InlineData("| a row without a delimiter |")]
    [InlineData("| a row |\nand a text")]
    [InlineData("``` not a `fence`")]
    [InlineData("~~ two signs")]
    public void Parse_Should_LeaveATextAsItIs_WhenItOnlyLooksLikeAnotherBlock(string text)
    {
        var block = FormattedText.Parse(text).Should().ContainSingle().Which;

        block.Kind.Should().Be(FormattedBlockKind.Paragraph);
        block.Text.Should().Be(text.Replace("`fence`", "fence", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("* * *")]
    [InlineData("___")]
    [InlineData("- - -")]
    public void Parse_Should_ReadASeparator(string text) =>
        FormattedText.Parse(text).Should().ContainSingle().Which.Kind.Should().Be(FormattedBlockKind.Separator);

    [Fact]
    public void Parse_Should_KeepListsApart_AndNestTheirItems()
    {
        var blocks = FormattedText.Parse("- a\n  - b\n    - c\n - almost aligned\n- d\n\n  text of d\n\ntext after the list\n\t1) with a tab");

        blocks.Select(block => (block.Kind, block.Level, block.Marker, block.Text)).Should().Equal(
            (FormattedBlockKind.ListItem, 0, "\u2022", "a"),
            (FormattedBlockKind.ListItem, 1, "\u2022", "b"),
            (FormattedBlockKind.ListItem, 2, "\u2022", "c"),
            (FormattedBlockKind.ListItem, 0, "\u2022", "almost aligned"),
            (FormattedBlockKind.ListItem, 0, "\u2022", "d"),
            (FormattedBlockKind.Paragraph, 1, "", "text of d"),
            (FormattedBlockKind.Paragraph, 0, "", "text after the list"),
            (FormattedBlockKind.ListItem, 0, "1)", "with a tab"));
    }

    [Fact]
    public void Parse_Should_ReadCodeAsItIs_WhereverItStands()
    {
        var blocks = FormattedText.Parse("1. Run it:\n   ```bash title\n   dotnet test\n     --no-build\n x\n   ```\n~~~~\n```\n**a**\n~~~~~\n```\nnever closed\n");

        blocks.Select(block => (block.Kind, block.Level, block.Marker, block.Text)).Should().Equal(
            (FormattedBlockKind.ListItem, 0, "1.", "Run it:"),
            (FormattedBlockKind.Code, 1, "bash", "dotnet test\n  --no-build\nx"),
            (FormattedBlockKind.Code, 0, "", "```\n**a**"),
            (FormattedBlockKind.Code, 0, "", "never closed\n"));
    }

    [Fact]
    public void Parse_Should_SeparateQuotesFromWhatIsAroundThem()
    {
        var blocks = FormattedText.Parse("Before\n> a\n>\n> b\nafter\n- item\n  > in the item\n| only | a header |\n|---|");

        blocks.Select(block => (block.Kind, block.Level, block.Text)).Should().Equal(
            (FormattedBlockKind.Paragraph, 0, "Before"),
            (FormattedBlockKind.Quote, 0, "a"),
            (FormattedBlockKind.Quote, 0, "b"),
            (FormattedBlockKind.Paragraph, 0, "after"),
            (FormattedBlockKind.ListItem, 0, "item"),
            (FormattedBlockKind.Quote, 1, "in the item"),
            (FormattedBlockKind.Table, 0, ""));
        blocks[^1].Rows.Should().ContainSingle().Which.IsHeader.Should().BeTrue();
    }

    [Fact]
    public void Parse_Should_EndACellAtItsSign_AlsoWhenACodeSignIsNeverClosed()
    {
        var rows = FormattedText.Parse("|a|b|\n|-|-|\n| ` | c\n|||")[0].Rows;

        rows.Select(row => string.Join('/', row.Cells.Select(cell => string.Concat(cell.Select(span => span.Text))))).Should().Equal("a/b", "`/c", "/");
    }

    [Theory]
    [InlineData("a **b** c", "a |b:Bold| c")]
    [InlineData("a __b__ c", "a |b:Bold| c")]
    [InlineData("a *b* c", "a |b:Italic| c")]
    [InlineData("a _b_ c", "a |b:Italic| c")]
    [InlineData("***a***", "a:Bold, Italic")]
    [InlineData("**a *b* c**", "a :Bold|b:Bold, Italic| c:Bold")]
    [InlineData("*a **b***", "a :Italic|b:Bold, Italic")]
    [InlineData("**`a`**", "a:Bold, Code")]
    [InlineData("**a `**` b**", "a :Bold|**:Bold, Code| b:Bold")]
    [InlineData("*a \\* b*", "a * b:Italic")]
    [InlineData("**a**b", "a:Bold|b")]
    [InlineData("*a *b c* d*", "a *b c:Italic| d*")]
    [InlineData("(*a*), \"*b*\"", "(|a:Italic|), \"|b:Italic|\"")]
    [InlineData("*\"a\"*", "\"a\":Italic")]
    [InlineData("*(a)*", "(a):Italic")]
    [InlineData("*[a](b)*", "a (b):Italic")]
    [InlineData("*`a`*", "a:Italic, Code")]
    [InlineData("*_a_*", "a:Italic")]
    [InlineData("_*a*_", "a:Italic")]
    [InlineData("`a``b`", "a``b:Code")]
    [InlineData("`` `a` ``", "`a`:Code")]
    [InlineData("` `", " :Code")]
    [InlineData("` a`", " a:Code")]
    [InlineData("a ` b", "a ` b")]
    [InlineData("a `` b ` c", "a `` b ` c")]
    [InlineData("[the guide](docs/guide.md)", "the guide (docs/guide.md)")]
    [InlineData("[**bold**](a \"title\")", "bold:Bold| (a)")]
    [InlineData("![a picture](a.png)", "a picture (a.png)")]
    [InlineData("[https://example.org](https://example.org)", "https://example.org")]
    [InlineData("[ ] open, [x] done!", "[ ] open, [x] done!")]
    [InlineData("a\\*b\\_c\\\\d", "a*b_c\\d")]
    [InlineData("\\`a\\` \\[b\\](c) \\# \\> \\|", "`a` [b](c) # > |")]
    [InlineData("a\\\\*b*", "a\\*b*")]
    [InlineData("C:\\temp\\new", "C:\\temp\\new")]
    [InlineData("the end \\", "the end \\")]
    public void Parse_Should_ReadTheStylesOfWords(string text, string expected) => describe(text).Should().Be(expected);

    [Theory]
    [InlineData("src/*.cs and tests/*.cs")]
    [InlineData("src/*a* and name.*a*")]
    [InlineData("**/*.cs, **/*.md")]
    [InlineData("2*3*4")]
    [InlineData("2 * 3 * 4")]
    [InlineData("snake_case_name")]
    [InlineData("_private and other")]
    [InlineData("other_ and _private")]
    [InlineData("a * b")]
    [InlineData("*args and **kwargs")]
    [InlineData("a **** b")]
    [InlineData("**not closed")]
    [InlineData("*not closed\nin its line*")]
    [InlineData("a*")]
    [InlineData("*.cs*")]
    [InlineData("**a **")]
    [InlineData("*a \\")]
    public void Parse_Should_LeaveASignAsItIs_WhereItCanMeanSomethingElse(string text) =>
        FormattedText.Parse(text).Should().ContainSingle().Which.Spans.Should().ContainSingle().Which.Should().Be(new FormattedSpan(text));

    [Fact]
    public void Parse_Should_ShowALineAsItIs_WhenNobodyWroteItByHand()
    {
        var line = "**a**" + new string('x', 10_000);

        FormattedText.Parse(line).Should().ContainSingle().Which.Spans.Should().Equal(new FormattedSpan(line));
    }

    [Fact]
    public void Parse_Should_ReadALineFullOfSignsThatNothingCloses()
    {
        var line = string.Join(' ', Enumerable.Repeat("*a", 3_300));

        FormattedText.Parse(line).Should().ContainSingle().Which.Spans.Should().Equal(new FormattedSpan(line));
    }

    [Fact]
    public void Blocks_Should_BeReadInTheDirectionOfTheirWords_WithoutTheCodeInThem()
    {
        const string persian = "\u0645\u062A\u062F";
        var blocks = FormattedText.Parse($"{persian} `GreeterServiceOfTheSample`\n\n`{persian}` is the word.\n\n| {persian} |\n|---|\n| `code of the sample` |\n\n```\n{persian}\n```");

        blocks.Select(block => (block.Kind, block.IsRightToLeft)).Should().Equal(
            (FormattedBlockKind.Paragraph, true),
            (FormattedBlockKind.Paragraph, false),
            (FormattedBlockKind.Table, true),
            (FormattedBlockKind.Code, false));
    }

    [Fact]
    public void Text_Should_HaveOneDirectionAsAWhole_AlsoWhenABlockHasAnother()
    {
        const string persian = "\u0641\u0627\u06CC\u0644\u200C\u0647\u0627\u06CC \u062A\u063A\u06CC\u06CC\u0631\u06A9\u0631\u062F\u0647";

        FormattedText.IsRightToLeft(FormattedText.Parse($"{persian}:\n\n- README.md\n\n```\n{new string('x', 100)}\n```")).Should().BeTrue();
        FormattedText.IsRightToLeft(FormattedText.Parse($"The files that changed:\n\n- README.md\n- `{persian}`")).Should().BeFalse();
        FormattedText.IsRightToLeft([]).Should().BeFalse();
    }

    [Fact]
    public void Text_Should_BeThere()
    {
        var withoutText = () => FormattedText.Parse(null!);
        var withoutBlocks = () => FormattedText.IsRightToLeft(null!);

        withoutText.Should().Throw<ArgumentNullException>();
        withoutBlocks.Should().Throw<ArgumentNullException>();
    }

    private static string describe(string text) =>
        string.Join('|', FormattedText.Parse(text).Single().Spans.Select(span => span.Styles == FormattedStyles.None ? span.Text : $"{span.Text}:{span.Styles}"));
}
