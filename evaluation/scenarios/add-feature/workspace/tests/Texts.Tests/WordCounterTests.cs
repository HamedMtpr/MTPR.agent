using Xunit;

namespace Texts.Tests;

public class WordCounterTests
{
    [Fact]
    public void Count_Should_CountTheWords() => Assert.Equal(3, WordCounter.Count("one two  three"));

    [Fact]
    public void Count_Should_ReturnZero_ForABlankText() => Assert.Equal(0, WordCounter.Count("   "));
}
