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
    public void CreateRequest_Should_Throw_When_ModelIsBlank()
    {
        var conversation = new Conversation();

        var actual = () => conversation.CreateRequest(" ");

        actual.Should().Throw<ArgumentException>();
    }
}
