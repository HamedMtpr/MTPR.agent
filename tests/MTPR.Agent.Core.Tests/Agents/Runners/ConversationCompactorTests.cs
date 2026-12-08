using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Runners;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Runners;

public sealed class ConversationCompactorTests : UnitTest
{
    private const string notice =
        " more characters of this earlier message were removed to keep the conversation within its limit."
        + " Use a tool again when what they said is needed.]";

    [Fact]
    public void Compact_Should_ChangeNothing_When_TheConversationIsWithinItsLimit()
    {
        var conversation = createConversation("instructions", "task", text('a', 1_000), text('b', 1_000), "c", "d", "e", "f");
        var before = conversation.Messages.ToList();

        var actual = ConversationCompactor.Compact(conversation, 2_023);

        actual.Should().Be(0);
        conversation.Messages.Should().Equal(before);
    }

    [Fact]
    public void Compact_Should_ShortenTheOldestLongMessages_UntilTheConversationIsWithinItsLimit()
    {
        var conversation = createConversation("instructions", "task", text('a', 1_000), text('b', 1_000), text('c', 1_000), "d", "e", "f", "g");

        var actual = ConversationCompactor.Compact(conversation, 2_000);

        // The first shortening is not enough and the second one is, so the third long message stays.
        actual.Should().Be(2);
        conversation.Messages.Select(message => message.Content).Should().Equal(
            "task",
            $"{text('a', 300)}{Environment.NewLine}[700{notice}",
            $"{text('b', 300)}{Environment.NewLine}[700{notice}",
            text('c', 1_000),
            "d",
            "e",
            "f",
            "g");
    }

    [Fact]
    public void Compact_Should_KeepTheTaskAndTheLatestMessages_AsTheyAre()
    {
        var task = text('t', 2_000);
        var conversation = createConversation(null, task, text('a', 2_000), text('w', 2_000), text('x', 2_000), text('y', 2_000), text('z', 2_000));

        var actual = ConversationCompactor.Compact(conversation, 100);

        actual.Should().Be(1);
        conversation.Messages[0].Content.Should().Be(task);
        conversation.Messages[1].Content.Should().StartWith(text('a', 300)).And.EndWith(notice);
        conversation.Messages.Skip(2).Select(message => message.Content.Length).Should().AllBeEquivalentTo(2_000);
    }

    [Fact]
    public void Compact_Should_KeepTheRoleOfAShortenedMessage()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("task");
        conversation.AddAssistantMessage(text('a', 1_000));
        conversation.AddUserMessage(text('b', 1_000));
        Enumerable.Range(0, 4).ToList().ForEach(_ => conversation.AddUserMessage("recent"));

        ConversationCompactor.Compact(conversation, 100);

        conversation.Messages.Take(3).Select(message => message.Role).Should().Equal(ChatRole.User, ChatRole.Assistant, ChatRole.User);
    }

    [Fact]
    public void Compact_Should_LeaveAShortMessage_BecauseShorteningItSavesNothing()
    {
        var conversation = createConversation("instructions", "task", text('a', 599), text('b', 600), "c", "d", "e", "f");

        var actual = ConversationCompactor.Compact(conversation, 100);

        actual.Should().Be(1);
        conversation.Messages[1].Content.Should().Be(text('a', 599));
        conversation.Messages[2].Content.Should().Be($"{text('b', 300)}{Environment.NewLine}[300{notice}");
    }

    [Fact]
    public void Compact_Should_CountTheInstructions()
    {
        var withInstructions = createConversation(text('i', 500), "task", text('a', 1_000), "c", "d", "e", "f");
        var withoutInstructions = createConversation(null, "task", text('a', 1_000), "c", "d", "e", "f");

        ConversationCompactor.Compact(withInstructions, 1_100).Should().Be(1);
        ConversationCompactor.Compact(withoutInstructions, 1_100).Should().Be(0);
    }

    [Fact]
    public void Compact_Should_NotShortenAMessageTwice()
    {
        var conversation = createConversation("instructions", "task", text('a', 1_000), "c", "d", "e", "f");

        var first = ConversationCompactor.Compact(conversation, 100);
        var shortened = conversation.Messages[1].Content;
        var second = ConversationCompactor.Compact(conversation, 100);

        first.Should().Be(1);
        second.Should().Be(0);
        conversation.Messages[1].Content.Should().Be(shortened);
        shortened.Length.Should().BeLessThan(600);
    }

    [Fact]
    public void Compact_Should_NotCutBetweenTheTwoCharactersOfASurrogatePair()
    {
        var content = $"{text('a', 299)}\U0001F600{text('b', 700)}";
        var conversation = createConversation(null, "task", content, "c", "d", "e", "f");

        ConversationCompactor.Compact(conversation, 100);

        conversation.Messages[1].Content.Should().Be($"{text('a', 299)}{Environment.NewLine}[702{notice}");
    }

    private static Conversation createConversation(string? instructions, params string[] messages)
    {
        var conversation = new Conversation(instructions);

        foreach (var message in messages)
        {
            conversation.AddUserMessage(message);
        }

        return conversation;
    }

    private static string text(char character, int length) => new(character, length);
}
