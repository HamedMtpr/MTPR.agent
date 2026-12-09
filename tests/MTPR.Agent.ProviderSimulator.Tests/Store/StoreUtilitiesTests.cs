using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Store;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Store;

public sealed class StoreUtilitiesTests : UnitTest
{
    [Fact]
    public void ConversationHash_Should_FollowFromTheHashOfTheConversationBefore()
    {
        ConversationMessage first = new(ConversationMessage.System, "Be brief.");
        ConversationMessage second = new(ConversationMessage.User, "Hi");

        var actual = ConversationHash.Prefixes([first, second]);

        actual.Should().HaveCount(2);
        actual[0].Should().Be(ConversationHash.Extend(string.Empty, first)).And.HaveLength(64).And.MatchRegex("^[0-9a-f]+$");
        actual[1].Should().Be(ConversationHash.Extend(actual[0], second)).And.NotBe(actual[0]);
        ConversationHash.Prefixes([]).Should().BeEmpty();
    }

    [Fact]
    public void ConversationHash_Should_TellConversationsApart()
    {
        var expected = ConversationHash.Prefixes([new(ConversationMessage.User, "a"), new(ConversationMessage.Assistant, "b")])[^1];

        // Another text, another role, another order and another split of the same characters are other conversations.
        ConversationHash.Prefixes([new(ConversationMessage.User, "a"), new(ConversationMessage.Assistant, "c")])[^1].Should().NotBe(expected);
        ConversationHash.Prefixes([new(ConversationMessage.User, "a"), new(ConversationMessage.User, "b")])[^1].Should().NotBe(expected);
        ConversationHash.Prefixes([new(ConversationMessage.Assistant, "b"), new(ConversationMessage.User, "a")])[^1].Should().NotBe(expected);
        ConversationHash.Prefixes([new(ConversationMessage.User, "a\nassistant\nb")])[^1].Should().NotBe(expected);
        ConversationHash.Prefixes([new(ConversationMessage.User, "a"), new(ConversationMessage.Assistant, "b")])[^1].Should().Be(expected);
    }

    [Fact]
    public void ConversationHash_Should_TreatTextsThatDifferOnlyInTheirLineEndsAsTheSame()
    {
        ConversationMessage unix = new(ConversationMessage.User, "<tool_result>\nREADME.md\n</tool_result>");
        ConversationMessage windows = new(ConversationMessage.User, "<tool_result>\r\nREADME.md\r\n</tool_result>");
        ConversationMessage other = new(ConversationMessage.User, "<tool_result>\n\nREADME.md\n</tool_result>");

        ConversationHash.Extend("seed", windows).Should().Be(ConversationHash.Extend("seed", unix));
        ConversationHash.Extend("seed", other).Should().NotBe(ConversationHash.Extend("seed", unix));
        ConversationHash.Same(unix, windows).Should().BeTrue();
        ConversationHash.Same(unix, other).Should().BeFalse();
        ConversationHash.Same(unix, unix with { Role = ConversationMessage.Assistant }).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(4000, 1000)]
    public void TokenEstimate_Should_CountFourCharactersAsOneToken_RoundedUp(int characters, int expected)
    {
        TokenEstimate.Of(characters).Should().Be(expected);
        TokenEstimate.CharactersPerToken.Should().Be(4);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("run-20261209-180600")]
    [InlineData("Fix_Bug.01-replay")]
    [InlineData("7")]
    public void RunNames_Should_AcceptPlainNames(string name)
    {
        RunNames.IsValid(name).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("-starts-with-a-hyphen")]
    [InlineData(".hidden")]
    [InlineData("two words")]
    [InlineData("a/b")]
    [InlineData("r\u00E9sum\u00E9")]
    public void RunNames_Should_RejectNamesThatDoNotFitAnAddress(string name)
    {
        RunNames.IsValid(name).Should().BeFalse();
    }

    [Fact]
    public void RunNames_Should_LimitTheLengthOfAName()
    {
        RunNames.IsValid(new string('a', 100)).Should().BeTrue();
        RunNames.IsValid(new string('a', 101)).Should().BeFalse();
    }

    [Fact]
    public void RunNames_Should_NameARunAfterTheTimeOfItsStart()
    {
        var actual = RunNames.At(new DateTimeOffset(2026, 12, 9, 20, 5, 7, TimeSpan.FromHours(3.5)));

        actual.Should().Be("run-20261209-163507");
        RunNames.IsValid(actual).Should().BeTrue();
    }
}
