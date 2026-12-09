using MTPR.Agent.Core.Runners;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Runners;

public sealed class BoundedOutputTests : UnitTest
{
    [Fact]
    public void ToString_Should_KeepEverything_When_NoLimitIsGiven()
    {
        var output = new BoundedOutput(null);

        output.Append("first ");
        output.Append("second");

        output.ToString().Should().Be("first second");
    }

    [Fact]
    public void ToString_Should_KeepEverything_When_TheTextIsWithinTheLimit()
    {
        var output = new BoundedOutput(10);

        output.Append("0123456789");

        output.ToString().Should().Be("0123456789");
    }

    [Fact]
    public void ToString_Should_KeepTheBeginningAndTheEnd_When_TheTextExceedsTheLimit()
    {
        var output = new BoundedOutput(10);

        output.Append("0123456");
        output.Append("789abcdefghij");

        output.ToString().Should().Be($"01234{Environment.NewLine}[10 characters were removed here to keep the output within its limit.]{Environment.NewLine}fghij");
    }

    [Fact]
    public void ToString_Should_KeepOnlyTheEnd_When_TheLimitIsOneCharacter()
    {
        var output = new BoundedOutput(1);

        output.Append("abc");

        output.ToString().Should().Be($"{Environment.NewLine}[2 characters were removed here to keep the output within its limit.]{Environment.NewLine}c");
    }

    [Fact]
    public void ToString_Should_KeepOnlyTheNote_When_NothingMayBeKept()
    {
        var output = new BoundedOutput(0);

        output.Append("abc");

        output.ToString().Should().Be($"{Environment.NewLine}[3 characters were removed here to keep the output within its limit.]{Environment.NewLine}");
    }

    [Fact]
    public void ToString_Should_NotKeepHalfOfACharacterPair()
    {
        // The limit cuts the first pair after its first half and the last pair before its second half.
        var output = new BoundedOutput(4);

        output.Append("a\U0001F600bcd\U0001F600e");

        var actual = output.ToString();

        actual.Should().StartWith($"a{Environment.NewLine}[").And.EndWith($"]{Environment.NewLine}e");
        actual.Should().NotContain("\uD83D").And.NotContain("\uDE00");
    }

    [Theory]
    [InlineData("short", 10, "short")]
    [InlineData("exactly-10", 10, "exactly-10")]
    public void Shorten_Should_ReturnTheText_When_ItIsWithinTheLimit(string text, int limit, string expected)
    {
        BoundedOutput.Shorten(text, limit).Should().Be(expected);
    }

    [Fact]
    public void Shorten_Should_ReturnTheText_When_NoLimitIsGiven()
    {
        BoundedOutput.Shorten("text", null).Should().Be("text");
    }

    [Fact]
    public void Shorten_Should_KeepTheBeginningAndTheEnd_When_TheTextExceedsTheLimit()
    {
        var actual = BoundedOutput.Shorten("0123456789abcdefghij", 6);

        actual.Should().Be($"012{Environment.NewLine}[14 characters were removed here to keep the output within its limit.]{Environment.NewLine}hij");
    }
}
