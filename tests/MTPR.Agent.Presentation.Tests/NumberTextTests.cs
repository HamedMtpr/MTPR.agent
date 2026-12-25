using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

public sealed class NumberTextTests : UnitTest
{
    [Theory]
    [InlineData("0.5", "0.5")]
    [InlineData(" 1500 ", "1500")]
    [InlineData(".25", "0.25")]
    [InlineData("3.", "3")]
    [InlineData("\u06F1\u06F2\u066B\u06F5", "12.5")]
    [InlineData("\u0661\u0662", "12")]
    public void TryRead_Should_ReadTheDigitsOfAnyScript(string text, string expected)
    {
        NumberText.TryRead(text, out var number).Should().BeTrue();
        NumberText.Of(number).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0,5")]
    [InlineData("1 500")]
    [InlineData("-1")]
    [InlineData("1e3")]
    [InlineData("half")]
    public void TryRead_Should_NotGuess(string text) => NumberText.TryRead(text, out _).Should().BeFalse();

    [Fact]
    public void Of_Should_WriteANumberInTheFormInWhichItCanBeReadAgain()
    {
        NumberText.Of(0.10m).Should().Be("0.1");
        NumberText.Of(1234567.0000000001m).Should().Be("1234567.0000000001");
        NumberText.Of(0m).Should().Be("0");
    }
}
