using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models;

public sealed class ConversationTests : UnitTest
{
    [Fact]
    public void CreateRequest_Should_PutSystemInstructionFirst()
    {
        var conversation = new Conversation("Be concise.");

        conversation.AddUserMessage("Hi");

        var actual = conversation.CreateRequest("model-a");

        actual.Messages.Should().HaveCount(2);
        actual.Messages[0].Should().Be(new ChatMessage(ChatRole.System, "Be concise."));
        actual.Messages[1].Should().Be(new ChatMessage(ChatRole.User, "Hi"));
    }

    [Fact]
    public void CreateRequest_Should_OmitSystemMessage_When_NoInstructionProvided()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Hi");

        var actual = conversation.CreateRequest("model-a");

        actual.Messages.Should().ContainSingle();
    }

    [Fact]
    public void CreateRequest_Should_KeepMessagesInOrder()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");
        conversation.AddAssistantMessage("Answer");
        conversation.AddUserMessage("Follow-up");

        var actual = conversation.CreateRequest("model-a", 0.2, 100);

        actual.Messages.Select(message => message.Role)
            .Should().Equal(ChatRole.User, ChatRole.Assistant, ChatRole.User);
        actual.Temperature.Should().Be(0.2);
        actual.MaxOutputTokens.Should().Be(100);
    }

    [Fact]
    public void Messages_Should_ExposeAddedMessages()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Hi");

        var actual = conversation.Messages;

        actual.Should().Equal(new ChatMessage(ChatRole.User, "Hi"));
    }

    [Fact]
    public void AddUserMessage_Should_Throw_When_ContentIsBlank()
    {
        var conversation = new Conversation();

        var actual = () => conversation.AddUserMessage(" ");

        actual.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReplaceMessage_Should_ChangeTheTextAndKeepTheRole()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");
        conversation.AddAssistantMessage("A long answer");
        conversation.ReplaceMessage(1, "Answer");

        conversation.Messages.Should().Equal(new ChatMessage(ChatRole.User, "Question"), new ChatMessage(ChatRole.Assistant, "Answer"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ReplaceMessage_Should_Throw_When_ThereIsNoMessageAtTheIndex(int index)
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");

        var act = () => conversation.ReplaceMessage(index, "Other");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ReplaceMessage_Should_Throw_When_ContentIsBlank()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");

        var act = () => conversation.ReplaceMessage(0, " ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Conversation_Should_KeepEveryTextWithLineFeeds_WhateverSystemWroteIt()
    {
        // The agent builds its instructions with the line ends of its system, and a tool result brings the line ends of a file or of a command.
        var conversation = new Conversation("Line one.\r\nLine two.\nLine three.");

        conversation.AddUserMessage("The task\r\nin two lines.");
        conversation.AddAssistantMessage("An answer\r\nin two lines.");
        conversation.AddUserMessage("<tool_result>\r\nfirst\r\nsecond\r\n</tool_result>");
        conversation.ReplaceMessage(2, "<tool_result>\r\nshortened\r\n</tool_result>");

        var actual = conversation.CreateRequest("model-a");

        conversation.SystemInstruction.Should().Be("Line one.\nLine two.\nLine three.");
        actual.Messages.Select(message => message.Content).Should().Equal(
            "Line one.\nLine two.\nLine three.",
            "The task\nin two lines.",
            "An answer\nin two lines.",
            "<tool_result>\nshortened\n</tool_result>");
    }

    [Fact]
    public void AddAssistantMessage_Should_KeepTheNativeCalls_AndAllowAnEmptyText()
    {
        var conversation = new Conversation();
        NativeToolCall[] calls = [new("call_1", "read_file", """{"path":"a.md"}""")];

        conversation.AddAssistantMessage("Reading\r\nnow.", calls);
        conversation.AddAssistantMessage(string.Empty, calls);

        conversation.Messages[0].Should().BeEquivalentTo(new ChatMessage(ChatRole.Assistant, "Reading\nnow.") { ToolCalls = calls });
        conversation.Messages[1].Content.Should().BeEmpty();
        conversation.Messages[1].ToolCalls.Should().Equal(calls);
    }

    [Fact]
    public void AddAssistantMessage_Should_Throw_When_TheCallsAreMissingOrNone()
    {
        var conversation = new Conversation();

        var withoutText = () => conversation.AddAssistantMessage(null!, [new NativeToolCall("1", "read_file", "{}")]);
        var withoutCalls = () => conversation.AddAssistantMessage("text", null!);
        var noCall = () => conversation.AddAssistantMessage("text", []);

        withoutText.Should().Throw<ArgumentNullException>();
        withoutCalls.Should().Throw<ArgumentNullException>();
        noCall.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AddToolResult_Should_BindTheResultToItsCall()
    {
        var conversation = new Conversation();

        conversation.AddToolResult("call_1", "read_file", "Failed\r\nNo such file.", isError: true);

        conversation.Messages.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ChatMessage(ChatRole.Tool, "Failed\nNo such file.") { ToolCallId = "call_1", ToolName = "read_file", IsError = true });
    }

    [Fact]
    public void AddToolResult_Should_Throw_When_APartIsMissing()
    {
        var conversation = new Conversation();

        var withoutId = () => conversation.AddToolResult(null!, "read_file", "content", false);
        var withoutName = () => conversation.AddToolResult("call_1", null!, "content", false);
        var withoutContent = () => conversation.AddToolResult("call_1", "read_file", " ", false);

        withoutId.Should().Throw<ArgumentNullException>();
        withoutName.Should().Throw<ArgumentNullException>();
        withoutContent.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReplaceToolCalls_Should_ChangeTheCallsAndKeepTheText()
    {
        var conversation = new Conversation();
        NativeToolCall[] shortened = [new("call_1", "write_file", "{}")];

        conversation.AddAssistantMessage("Writing.", [new NativeToolCall("call_1", "write_file", """{"content":"long"}""")]);
        conversation.ReplaceToolCalls(0, shortened);

        conversation.Messages[0].Content.Should().Be("Writing.");
        conversation.Messages[0].ToolCalls.Should().Equal(shortened);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ReplaceToolCalls_Should_Throw_When_ThereIsNoMessageAtTheIndex(int index)
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");

        var act = () => conversation.ReplaceToolCalls(index, []);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ReplaceToolCalls_Should_Throw_When_TheCallsDoNotMatchThoseOfTheMessage()
    {
        var conversation = new Conversation();

        conversation.AddAssistantMessage("Writing.", [new NativeToolCall("call_1", "write_file", "{}")]);

        var missing = () => conversation.ReplaceToolCalls(0, null!);
        var other = () => conversation.ReplaceToolCalls(0, []);

        missing.Should().Throw<ArgumentNullException>();
        other.Should().Throw<ArgumentException>().WithMessage("Every call of the message needs one call that replaces it.*");
    }

    [Fact]
    public void Keep_Should_MarkOnlyTheMessageThatStaysInFull()
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");
        conversation.AddAssistantMessage("Answer");
        conversation.Keep(1);

        conversation.IsKept(0).Should().BeFalse();
        conversation.IsKept(1).Should().BeTrue();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Keep_Should_Throw_When_ThereIsNoMessageAtTheIndex(int index)
    {
        var conversation = new Conversation();

        conversation.AddUserMessage("Question");

        var act = () => conversation.Keep(index);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void WithInstructions_Should_CopyTheMessages_AndLeaveThisConversationAsItIs()
    {
        var conversation = new Conversation("old");

        conversation.AddUserMessage("Question");
        conversation.Keep(0);

        var copy = conversation.WithInstructions("new");

        copy.AddAssistantMessage("Answer");
        copy.Keep(1);

        copy.SystemInstruction.Should().Be("new");
        copy.Messages.Select(message => message.Content).Should().Equal("Question", "Answer");
        copy.IsKept(0).Should().BeTrue();
        conversation.SystemInstruction.Should().Be("old");
        conversation.Messages.Should().ContainSingle();
        conversation.IsKept(1).Should().BeFalse();
    }

    [Fact]
    public void CreateRequest_Should_Throw_When_ModelIsBlank()
    {
        var conversation = new Conversation();

        var actual = () => conversation.CreateRequest(" ");

        actual.Should().Throw<ArgumentException>();
    }
}
