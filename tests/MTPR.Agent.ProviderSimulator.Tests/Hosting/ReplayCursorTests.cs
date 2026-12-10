using MTPR.Agent.ProviderSimulator.Hosting;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Store;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Hosting;

public sealed class ReplayCursorTests : UnitTest
{
    private static readonly ConversationMessage task = new(ConversationMessage.User, "List the files.");
    private static readonly ConversationMessage result = new(ConversationMessage.User, "a.txt");

    [Fact]
    public void Next_Should_SupplyTheRecordedAnswers_ForTheRecordedRequests()
    {
        var cursor = cursorOf(strict: true, recorded([task], "first"), recorded([task, result], "second"));

        cursor.Next(requestOf(task)).Should().Be((SimulatedAnswer.Of("first"), null));
        cursor.Next(requestOf(task, result)).Should().Be((SimulatedAnswer.Of("second"), null));
    }

    [Fact]
    public void Next_Should_SupplyTheAnswerOfAScript_ForEveryRequest()
    {
        var cursor = cursorOf(strict: true, recorded([], "scripted"));

        cursor.Next(requestOf(task, result)).Should().Be((SimulatedAnswer.Of("scripted"), null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Next_Should_RefuseARequestBeyondTheEndOfTheRecording(bool strict)
    {
        var cursor = cursorOf(strict, recorded([task], "only"));

        cursor.Next(requestOf(task));

        var (answer, departure) = cursor.Next(requestOf(task));

        departure.Should().Be("The recording 'recorded' holds 1 exchange(s), and this is request 2 of the run.");
        answer.Failure.Should().Be(new SimulatedFailure { Kind = FailureKind.Status, Status = 400, Message = departure });
        cursor.Next(requestOf(task)).Departure.Should().Contain("this is request 3 of the run");
    }

    [Fact]
    public void Next_Should_SayWhichMessageDiffers()
    {
        var cursor = cursorOf(strict: false, recorded([task, result], "first"), recorded([task, result], "second"));

        var changed = cursor.Next(requestOf(task, result with { Text = "b.txt" }));
        var shorter = cursor.Next(requestOf(task));

        changed.Should().Be((SimulatedAnswer.Of("first"), "The request is not request 1 of the recording 'recorded': message 2 with the role 'user' differs."));
        shorter.Should().Be((SimulatedAnswer.Of("second"), "The request is not request 2 of the recording 'recorded': it has 1 message(s), and the recorded request has 2."));
    }

    [Fact]
    public void Next_Should_RefuseARequestThatDeparts_When_TheReplayIsStrict()
    {
        var cursor = cursorOf(strict: true, recorded([task, result], "first"), recorded([task], "second"));

        var (answer, departure) = cursor.Next(requestOf(task with { Role = ConversationMessage.Assistant }, result));

        departure.Should().Be("The request is not request 1 of the recording 'recorded': message 1 with the role 'assistant' differs.");
        answer.Text.Should().BeNull();
        answer.Failure.Should().Be(new SimulatedFailure { Kind = FailureKind.Status, Status = 400, Message = departure });

        // The run goes on with the next exchange of the recording.
        cursor.Next(requestOf(task)).Should().Be((SimulatedAnswer.Of("second"), null));
    }

    private static ReplayCursor cursorOf(bool strict, params Exchange[] exchanges) =>
        new("recorded", exchanges, strict, exchange => exchange.Messages!);

    private static Exchange recorded(ConversationMessage[] messages, string answer) => requestOf(messages) with { Answer = SimulatedAnswer.Of(answer) };

    private static Exchange requestOf(params ConversationMessage[] messages) =>
        new()
        {
            Messages = messages,
            MessageCount = messages.Length,
            ConversationHash = messages.Aggregate(string.Empty, ConversationHash.Extend),
        };
}
