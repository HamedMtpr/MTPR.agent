using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests;

public sealed class TextsTests : UnitTest
{
    [Fact]
    public void Shorten_Should_PutTheTextOnOneLine() =>
        Texts.Shorten("first line\r\n\n  second line  \n", 100).Should().Be("first line second line");

    [Fact]
    public void Shorten_Should_CutALongTextOff() =>
        Texts.Shorten("0123456789", 4).Should().Be("0123...");

    [Fact]
    public void Tail_Should_KeepAShortOutput() =>
        Texts.Tail("  error CS1002\r\n").Should().Be("error CS1002");

    [Fact]
    public void Tail_Should_KeepTheEndOfALongOutput()
    {
        var actual = Texts.Tail(new string('a', 700) + "the end");

        actual.Should().HaveLength(603).And.StartWith("...a").And.EndWith("the end");
    }

    [Fact]
    public void Quote_Should_SeparateTheTextsByCommas() =>
        Texts.Quote(["one", "two"]).Should().Be("'one', 'two'");

    [Fact]
    public void WithLineFeeds_Should_ReplaceTheLineEndsOfWindows() =>
        Texts.WithLineFeeds("a\r\nb\nc").Should().Be("a\nb\nc");

    [Fact]
    public void Lines_Should_LeaveOutEmptyLines_AndTheSpacesAroundALine() =>
        Texts.Lines(" a \r\n\r\n b\n").Should().Equal("a", "b");
}
