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

    [Fact]
    public void TimeOf_Should_WriteTheTimeOfTheDayOfTheUser()
    {
        DateTimeOffset moment = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

        Wording.TimeOf(moment).Should().Be(moment.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).And.MatchRegex("^[0-9]{2}:[0-9]{2}:07$");
    }
}
