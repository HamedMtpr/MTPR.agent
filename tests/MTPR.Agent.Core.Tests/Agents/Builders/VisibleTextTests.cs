using MTPR.Agent.Core.Builders;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Builders;

public sealed class VisibleTextTests : UnitTest
{
    [Theory]
    [InlineData("if (admin) \u202E{ //", "if (admin) <U+202E>{ //")]
    [InlineData("a\u2066b\u2069", "a<U+2066>b<U+2069>")]
    [InlineData("zero\u200Bwidth", "zero<U+200B>width")]
    [InlineData("\u001B[31mred", "<U+001B>[31mred")]
    [InlineData("old\rMac", "old<U+000D>Mac")]
    [InlineData("line\u2028separator", "line<U+2028>separator")]
    [InlineData("paragraph\u2029separator", "paragraph<U+2029>separator")]
    [InlineData("tag\U000E0041", "tag<U+E0041>")]
    [InlineData("filler\u3164\u115F\u1160\uFFA0", "filler<U+3164><U+115F><U+1160><U+FFA0>")]
    [InlineData("joiner\u034Fpattern\u2800", "joiner<U+034F>pattern<U+2800>")]
    [InlineData("form\uFE00\uFE0D\U000E0100\U000E01EF", "form<U+FE00><U+FE0D><U+E0100><U+E01EF>")]
    public void Of_Should_WriteAHiddenCharacterAsItsNumber(string text, string expected)
    {
        VisibleText.Of(text).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\tindented")]
    [InlineData("نمایش پیام\u200Cها")]
    [InlineData("\u200Eleft\u200F right \u200D")]
    [InlineData("\u0600\u06DD")]
    [InlineData("emoji 😀 ❤\uFE0F ❤\uFE0E")]
    [InlineData("한글")]
    public void Of_Should_KeepTheCharactersThatATextNeeds(string text)
    {
        VisibleText.Of(text).Should().Be(text);
    }

    [Theory]
    [InlineData("first\r\nsecond\n", "first\nsecond\n")]
    [InlineData("first\r\n\u202Esecond\n", "first\n<U+202E>second\n")]
    [InlineData("first\r\r\nsecond", "first<U+000D>\nsecond")]
    public void Of_Should_KeepTheLinesOfAText(string text, string expected)
    {
        VisibleText.Of(text).Should().Be(expected);
    }
}
