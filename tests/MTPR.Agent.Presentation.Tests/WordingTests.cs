using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

public sealed class WordingTests : UnitTest
{
    [Theory]
    [InlineData("succeeded", "Succeeded")]
    [InlineData("resourceLimitReached", "Resource limit reached")]
    [InlineData("modelRequested", "Model requested")]
    [InlineData("Failed", "Failed")]
    [InlineData("", "")]
    public void Words_Should_TurnANameOfTheProtocolIntoWords(string name, string expected)
    {
        Wording.Words(name).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, "0 tool calls")]
    [InlineData(1, "1 tool call")]
    [InlineData(2, "2 tool calls")]
    [InlineData(12345, "12,345 tool calls")]
    public void Count_Should_NameOneThingOrSeveral(long count, string expected)
    {
        Wording.Count(count, "tool call").Should().Be(expected);
    }

    [Theory]
    [InlineData("run_tests", "Run tests")]
    [InlineData("read_file", "Read file")]
    [InlineData("build", "Build")]
    [InlineData("__odd__name", "Odd name")]
    [InlineData("_", "_")]
    [InlineData("", "")]
    public void NameOf_Should_TurnTheNameOfAToolIntoWords(string tool, string expected)
    {
        Wording.NameOf(tool).Should().Be(expected);
    }

    [Theory]
    [InlineData("One line.", "One line.")]
    [InlineData("\r\n  \r\n  The first line that says something. \r\nThe next one.", "The first line that says something.")]
    [InlineData(" \n\t\n", "")]
    [InlineData("", "")]
    public void FirstLine_Should_TakeTheFirstLineThatSaysSomething(string text, string expected)
    {
        Wording.FirstLine(text).Should().Be(expected);
    }

    [Fact]
    public void FirstLine_Should_CutALongLine()
    {
        Wording.FirstLine(new string('a', 120)).Should().Be(new string('a', 120));
        Wording.FirstLine(new string('a', 121)).Should().Be(new string('a', 120) + "...");
    }

    [Theory]
    [InlineData("four", 4, "four")]
    [InlineData("fives", 4, "five...")]
    [InlineData("ab\U0001F600cd", 4, "ab\U0001F600...")]
    [InlineData("ab\U0001F600cd", 3, "ab...")]
    public void Cut_Should_ShowThatATextIsCut_AndKeepCharactersWhole(string text, int longest, string expected)
    {
        Wording.Cut(text, longest).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, "0.0 s")]
    [InlineData(2.44, "2.4 s")]
    [InlineData(60, "1 min 0 s")]
    [InlineData(185.6, "3 min 5 s")]
    [InlineData(7325, "122 min 5 s")]
    public void DurationOf_Should_WriteHowLongSomethingTook(double seconds, string expected)
    {
        Wording.DurationOf(TimeSpan.FromSeconds(seconds)).Should().Be(expected);
    }

    [Theory]
    [InlineData("0", "0 USD")]
    [InlineData("0.00009", "less than 0.0001 USD")]
    [InlineData("0.0001", "0.0001 USD")]
    [InlineData("0.01234", "0.0123 USD")]
    [InlineData("12.5", "12.5 USD")]
    public void CostOf_Should_WriteACostWithItsCurrency(string cost, string expected)
    {
        Wording.CostOf(decimal.Parse(cost, System.Globalization.CultureInfo.InvariantCulture), "USD").Should().Be(expected);
    }

    [Fact]
    public void TimeOf_Should_WriteTheTimeOfTheDayOfTheUser()
    {
        DateTimeOffset moment = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

        Wording.TimeOf(moment).Should().Be(moment.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).And.MatchRegex("^[0-9]{2}:[0-9]{2}:07$");
    }
}
