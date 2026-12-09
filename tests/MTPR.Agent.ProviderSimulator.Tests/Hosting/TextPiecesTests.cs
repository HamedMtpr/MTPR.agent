using MTPR.Agent.ProviderSimulator.Hosting;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Hosting;

public sealed class TextPiecesTests : UnitTest
{
    [Fact]
    public void Split_Should_CutATextIntoPiecesOfTheSameSize()
    {
        TextPieces.Split("abcdefgh", 3).Should().Equal("abc", "def", "gh");
        TextPieces.Split("abc", 3).Should().Equal("abc");
        TextPieces.Split("abc", 10).Should().Equal("abc");
        TextPieces.Split(string.Empty, 3).Should().BeEmpty();
    }

    [Fact]
    public void Split_Should_KeepTheTwoHalvesOfACharacterTogether()
    {
        const string smile = "\U0001F600";

        // The character takes the places 2 and 3, so a piece of three characters would end in the middle of it.
        TextPieces.Split("ab" + smile + "cd", 3).Should().Equal("ab" + smile, "cd");
        TextPieces.Split(smile + smile, 1).Should().Equal(smile, smile);
        TextPieces.Split("ab" + smile, 3).Should().Equal("ab" + smile);
        TextPieces.Cut("ab" + smile + "cd", 3).Should().Be("ab" + smile);
    }

    [Fact]
    public void Cut_Should_KeepTheBeginningOfAText()
    {
        TextPieces.Cut("abcdef", 4).Should().Be("abcd");
        TextPieces.Cut("abc", 4).Should().Be("abc");
        TextPieces.Cut("abc", 3).Should().Be("abc");
        TextPieces.Cut("abc", 1).Should().Be("a");
    }
}
