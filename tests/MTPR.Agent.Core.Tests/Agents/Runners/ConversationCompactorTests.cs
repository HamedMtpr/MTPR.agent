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
            $"{text('a', 300)}\n[700{notice}",
            $"{text('b', 300)}\n[700{notice}",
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
        conversation.Messages[2].Content.Should().Be($"{text('b', 300)}\n[300{notice}");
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

        conversation.Messages[1].Content.Should().Be($"{text('a', 299)}\n[702{notice}");
    }

    [Fact]
    public void Compact_Should_ReplaceTheLongArgumentsOfAnEarlierCall_WithANoteThatIsStillAJsonObject()
    {
        var conversation = new Conversation("instructions");
        var longArguments = $$"""{"path":"a.cs","content":"{{text('x', 1_000)}}"}""";

        conversation.AddUserMessage("task");
        conversation.AddAssistantMessage(string.Empty, [new NativeToolCall("call_1", "write_file", longArguments), new NativeToolCall("call_2", "read_file", "{}")]);
        conversation.AddToolResult("call_1", "write_file", $"Succeeded\n{text('r', 1_000)}", isError: false);
        Enumerable.Range(0, 4).ToList().ForEach(_ => conversation.AddUserMessage("recent"));

        var actual = ConversationCompactor.Compact(conversation, 1_000);

        // The arguments of a call count as its text does. A provider reads them as an object, so the note is an object as well.
        actual.Should().Be(2);
        var calls = conversation.Messages[1].ToolCalls;
        calls[0].Should().Be(new NativeToolCall(
            "call_1",
            "write_file",
            """{"removed":"The 1028 characters of the arguments of this earlier call were removed to keep the conversation within its limit."}"""));
        calls[1].Arguments.Should().Be("{}");
        conversation.Messages[2].Should().BeEquivalentTo(
            new ChatMessage(ChatRole.Tool, $"Succeeded\n{text('r', 290)}\n[710{notice}") { ToolCallId = "call_1", ToolName = "write_file" });
    }

    [Fact]
    public void Compact_Should_CountTheArgumentsOfTheCalls_AsPartOfTheConversation()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("task");
        conversation.AddAssistantMessage("short", [new NativeToolCall("call_1", "write_file", $$"""{"content":"{{text('x', 1_000)}}"}""")]);
        Enumerable.Range(0, 4).ToList().ForEach(_ => conversation.AddUserMessage("recent"));

        ConversationCompactor.Compact(conversation, 2_000).Should().Be(0);
        ConversationCompactor.Compact(conversation, 1_000).Should().Be(1);
        conversation.Messages[1].Content.Should().Be("short");
    }

    [Fact]
    public void Compact_Should_LeaveWhatTheConversationKeeps()
    {
        var conversation = createConversation("instructions", "task", text('a', 1_000), text('b', 1_000), "c", "d", "e", "f");

        conversation.Keep(1);

        var actual = ConversationCompactor.Compact(conversation, 100);

        actual.Should().Be(1);
        conversation.Messages[1].Content.Should().Be(text('a', 1_000));
        conversation.Messages[2].Content.Should().Be($"{text('b', 300)}\n[700{notice}");
    }

    [Fact]
    public void Condense_Should_ShortenEveryLongMessageInFrontOfTheEnd_ThatTheConversationDoesNotKeep()
    {
        var conversation = createConversation("instructions", text('t', 1_000), text('a', 1_000), "short", text('b', 1_000), text('c', 1_000));

        conversation.Keep(0);

        var actual = ConversationCompactor.Condense(conversation, 4);

        // The first message is the task of a run only when nothing else is kept. The end is the first message that stays as it is.
        actual.Should().Be(2);
        conversation.Messages.Select(message => message.Content).Should().Equal(
            text('t', 1_000),
            $"{text('a', 300)}\n[700{notice}",
            "short",
            $"{text('b', 300)}\n[700{notice}",
            text('c', 1_000));
    }

    [Fact]
    public void KeptLengthOf_Should_CountTheInstructions_AndTheTextAndTheCallsOfTheKeptMessages()
    {
        var conversation = createConversation("1234567", "12345", text('a', 1_000));

        conversation.AddAssistantMessage("123", [new NativeToolCall("call_1", "read_file", "{}")]);

        ConversationCompactor.KeptLengthOf(conversation).Should().Be(7);
        ConversationCompactor.KeptLengthOf(createConversation(null, "12345")).Should().Be(0);

        conversation.Keep(0);
        conversation.Keep(2);

        ConversationCompactor.KeptLengthOf(conversation).Should().Be(17);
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
