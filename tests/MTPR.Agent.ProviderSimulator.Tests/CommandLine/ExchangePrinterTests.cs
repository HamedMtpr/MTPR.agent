using MTPR.Agent.ProviderSimulator.CommandLine;
using MTPR.Agent.ProviderSimulator.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.CommandLine;

public sealed class ExchangePrinterTests : UnitTest
{
    private static readonly ConversationMessage system = new(ConversationMessage.System, "You are an agent.");
    private static readonly ConversationMessage task = new(ConversationMessage.User, "List the files.");
    private static readonly ConversationMessage toolCall = new(ConversationMessage.Assistant, "list_directory");
    private static readonly ConversationMessage toolResult = new(ConversationMessage.User, "a.txt\nb.txt");

    private static readonly Exchange waiting = new()
    {
        Id = 12,
        Run = "tour",
        Sequence = 2,
        Provider = "openai",
        Model = "gpt-4o",
        State = ExchangeStates.Waiting,
        Extends = 1,
        Added = [toolCall, toolResult],
        Messages = [system, task, toolCall, toolResult],
        MessageCount = 4,
        PromptTokens = 15,
    };

    [Fact]
    public void Write_Should_ShowWhatARequestAddsToItsConversation()
    {
        var actual = print(output => ExchangePrinter.Write(output, waiting, full: false));

        actual.Should().Be(
            """
            Request 12: call 2 of the run 'tour' to 'openai', model 'gpt-4o', 15 + 0 tokens, waiting.
            The caller expects a complete answer.
            The request extends call 1 of the run by 2 of its 4 message(s):

            [assistant]
            list_directory

            [user]
            a.txt
            b.txt

            """);
    }

    [Fact]
    public void Write_Should_ShowTheWholeConversation_When_ItIsAskedFor()
    {
        var actual = print(output => ExchangePrinter.Write(output, waiting with { Streamed = true }, full: true));

        actual.Should().Be(
            """
            Request 12: call 2 of the run 'tour' to 'openai', model 'gpt-4o', 15 + 0 tokens, waiting.
            The caller expects a streamed answer.
            The conversation has 4 message(s):

            [system]
            You are an agent.

            [user]
            List the files.

            [assistant]
            list_directory

            [user]
            a.txt
            b.txt

            """);
    }

    [Fact]
    public void Write_Should_ShowTheToolsThatARequestOffers_InItsNativeForm()
    {
        var parameters = System.Text.Json.JsonElement.Parse(
            """{ "tools": [{ "type": "function", "function": { "name": "list_directory", "description": "Lists a directory.", "parameters": {"type":"object"} } }] }""");

        var actual = print(output => ExchangePrinter.Write(output, waiting with { Parameters = parameters }, full: false));

        // The instructions of the native form neither describe a call nor list the tools, so the responder learns them here.
        actual.Should().Contain(
            """
            The caller expects a complete answer.
            The request offers 1 tool(s) in the native form of its protocol. Answer a call as a fenced block named tool_call that holds a JSON object with the "name" of the tool and its "arguments"; the simulator delivers every such block as a call of the protocol.
            - list_directory: Lists a directory.
              Arguments schema: {"type":"object"}
            The request extends call 1 of the run by 2 of its 4 message(s):
            """);
    }

    [Fact]
    public void Write_Should_ShowTheWholeConversation_When_TheRequestStartsOne()
    {
        var first = waiting with { Sequence = 1, Extends = null, Added = [system, task], Messages = [system, task], MessageCount = 2 };

        var actual = print(output => ExchangePrinter.Write(output, first, full: false));

        actual.Should().Contain("The conversation has 2 message(s):\n\n[system]\nYou are an agent.\n\n[user]\nList the files.\n");
    }

    [Fact]
    public void Write_Should_ShowTheAnswerOfAnExchangeThatHasOne()
    {
        var answered = waiting with { State = ExchangeStates.Answered, Answer = SimulatedAnswer.Of("Two files.", AnswerFinish.Length), AnsweredBy = AnswerSources.Responder, CompletionTokens = 3 };
        var failed = waiting with
        {
            State = ExchangeStates.Expired,
            Answer = new() { Failure = new() { Kind = FailureKind.Status, Status = 504 } },
            AnsweredBy = AnswerSources.Simulator,
            Note = "No responder answered within 600 second(s).",
        };

        var text = print(output => ExchangePrinter.Write(output, answered, full: false));
        var failure = print(output => ExchangePrinter.Write(output, failed, full: false));

        text.Should().StartWith("Request 12: call 2 of the run 'tour' to 'openai', model 'gpt-4o', 15 + 3 tokens, answered by 'responder'.\n")
            .And.EndWith("\n[answer: Length]\nTwo files.\n");
        failure.Should().StartWith("Request 12: call 2 of the run 'tour' to 'openai', model 'gpt-4o', 15 + 0 tokens, expired by 'simulator'. No responder answered within 600 second(s).\n")
            .And.EndWith("\n[answer: failure 'Status' 504]\n\n");
    }

    [Fact]
    public void WriteLine_Should_DescribeARun()
    {
        SimulatorRun live = new() { Name = "tour", Source = AnswerSources.Responder, Exchanges = 5, Waiting = 1, Current = true };
        SimulatorRun strict = new() { Name = "again", Source = AnswerSources.Replay, Replays = "tour", Strict = true, Exchanges = 5, Departures = 2 };
        var lenient = strict with { Strict = false };

        print(output => ExchangePrinter.WriteLine(output, live))
            .Should().Be("Run 'tour' (responder): 5 exchange(s), 1 waiting, 0 departure(s). This is the current run.\n");
        print(output => ExchangePrinter.WriteLine(output, strict))
            .Should().Be("Run 'again' (replay of 'tour', strict): 5 exchange(s), 0 waiting, 2 departure(s).\n");
        print(output => ExchangePrinter.WriteLine(output, lenient))
            .Should().Be("Run 'again' (replay of 'tour'): 5 exchange(s), 0 waiting, 2 departure(s).\n");
    }

    private static string print(Action<TextWriter> write)
    {
        StringWriter output = new();

        write(output);

        return output.ToString().ReplaceLineEndings("\n");
    }
}
