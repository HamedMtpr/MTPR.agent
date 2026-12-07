using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class MarkdownSectionParserTests : UnitTest
{
    private const string path = "docs/guide.md";

    [Fact]
    public void Parse_Should_SplitTheTextAtItsHeadings()
    {
        const string text =
            """
            # Guide

            How to use the agent.

            ## Install
            Copy the files.

            ## Run

            Start a task.
            It runs until it is done.
            """;

        var actual = MarkdownSectionParser.Parse(path, text);

        actual.Should().Equal(
            new DocumentSection(path, "Guide", 1, "How to use the agent."),
            new DocumentSection(path, "Guide > Install", 5, "Copy the files."),
            new DocumentSection(path, "Guide > Run", 8, $"Start a task.\nIt runs until it is done."));
    }

    [Fact]
    public void Parse_Should_TitleTheTextInFrontOfTheFirstHeading()
    {
        var actual = MarkdownSectionParser.Parse(path, "Read this first.\n\n# Guide\nText.");

        actual.Should().Equal(
            new DocumentSection(path, "Introduction", 1, "Read this first."),
            new DocumentSection(path, "Guide", 3, "Text."));
    }

    [Fact]
    public void Parse_Should_KeepAHeadingWithoutTextInTheTitlesOfItsSubsections()
    {
        var actual = MarkdownSectionParser.Parse(path, "# Guide\n## Tools\n### Search\nFinds text.");

        actual.Should().Equal(new DocumentSection(path, "Guide > Tools > Search", 3, "Finds text."));
    }

    [Fact]
    public void Parse_Should_ReplaceTheHeadingsOfTheSameAndOfDeeperLevels()
    {
        const string text =
            """
            # Guide
            ## Tools
            ### Search
            a
            ### Read
            b
            ## Limits
            c
            # Appendix
            d
            #### Detail
            e
            """;

        var actual = MarkdownSectionParser.Parse(path, text);

        actual.Select(section => section.Title).Should().Equal(
            "Guide > Tools > Search",
            "Guide > Tools > Read",
            "Guide > Limits",
            "Appendix",
            "Appendix > Detail");
    }

    [Fact]
    public void Parse_Should_TreatHeadingsInsideCodeBlocksAsCode()
    {
        const string text =
            """
            # Build
            ```bash
            # restore first
            dotnet build
            ```
            ~~~
            # not a heading either
            ~~~
            ## After
            Done.
            """;

        var actual = MarkdownSectionParser.Parse(path, text);

        actual.Should().HaveCount(2);
        actual[0].Title.Should().Be("Build");
        actual[0].Content.Should().Contain("# restore first").And.Contain("# not a heading either");
        actual[1].Should().Be(new DocumentSection(path, "Build > After", 9, "Done."));
    }

    [Theory]
    [InlineData("## Tools ##", "Tools")]
    [InlineData("##   Tools   ", "Tools")]
    [InlineData("   ## Tools", "Tools")]
    [InlineData("# C#", "C#")]
    [InlineData("###### Deep", "Deep")]
    public void Parse_Should_ReadTheTitleOfAHeading(string heading, string expected)
    {
        var actual = MarkdownSectionParser.Parse(path, $"{heading}\ntext");

        actual.Should().ContainSingle().Which.Title.Should().Be(expected);
    }

    [Theory]
    [InlineData("#NoSpace")]
    [InlineData("####### Seven")]
    [InlineData("    # Indented code")]
    [InlineData("#")]
    public void Parse_Should_TreatALineAsText_When_ItIsNoHeading(string line)
    {
        var actual = MarkdownSectionParser.Parse(path, $"{line}\ntext");

        actual.Should().ContainSingle().Which.Title.Should().Be("Introduction");
    }

    [Fact]
    public void Parse_Should_ReadWindowsLineEndings()
    {
        var actual = MarkdownSectionParser.Parse(path, "# Guide\r\nFirst.\r\nSecond.\r\n");

        actual.Should().Equal(new DocumentSection(path, "Guide", 1, "First.\nSecond."));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("# Only a heading")]
    public void Parse_Should_ReturnNothing_When_ThereIsNoText(string text)
    {
        var actual = MarkdownSectionParser.Parse(path, text);

        actual.Should().BeEmpty();
    }
}
