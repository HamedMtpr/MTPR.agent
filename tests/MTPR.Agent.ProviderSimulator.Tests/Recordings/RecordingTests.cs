using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Recordings;

public sealed class RecordingTests : UnitTest, IDisposable
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"mtpr-recording-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(file);

    [Fact]
    public void OfAnswers_Should_CreateAScript()
    {
        var actual = Recording.OfAnswers(SimulatedAnswer.Of("first"), SimulatedAnswer.Failing(FailureKind.Status, 503));

        actual.Format.Should().Be(Recording.FormatName);
        actual.Version.Should().Be(Recording.FormatVersion);
        actual.Run.Should().BeNull();
        actual.Exchanges.Should().HaveCount(2);
        actual.Exchanges[0].Should().Be(new RecordedExchange { Answer = SimulatedAnswer.Of("first") });
        actual.Exchanges[1].Added.Should().BeEmpty();
    }

    [Fact]
    public void ToJson_Should_WriteTextThatAPersonReads_AndThatComesBackUnchanged()
    {
        var recording = createRecording();

        var actual = recording.ToJson();

        actual.Should().Be(
            """
            {
              "format": "mtpr-provider-simulator-recording",
              "version": 1,
              "run": "tour",
              "exchanges": [
                {
                  "provider": "openai",
                  "model": "gpt-4o",
                  "added": [
                    {
                      "role": "system",
                      "text": [
                        "You are an agent.",
                        "Use <tools> & \"quotes\"."
                      ]
                    },
                    {
                      "role": "user",
                      "text": [
                        "List the files."
                      ]
                    }
                  ],
                  "answer": {
                    "text": [
                      "```tool_call",
                      "{\"name\":\"list_directory\"}",
                      "```"
                    ]
                  }
                },
                {
                  "provider": "openai",
                  "model": "gpt-4o",
                  "streamed": true,
                  "extends": 1,
                  "added": [],
                  "answer": {
                    "failure": {
                      "kind": "status",
                      "status": 503,
                      "retryAfterSeconds": 2
                    }
                  }
                }
              ]
            }

            """.ReplaceLineEndings("\n"));

        var read = Recording.Parse(actual);

        read.Run.Should().Be("tour");
        read.Exchanges.Should().HaveCount(2);
        read.Exchanges[0].Added.Should().Equal(recording.Exchanges[0].Added);
        read.Exchanges[0].Answer.Should().Be(recording.Exchanges[0].Answer);
        read.Exchanges[1].Should().BeEquivalentTo(recording.Exchanges[1]);
        read.ToJson().Should().Be(actual);
    }

    [Fact]
    public void Save_Should_WriteAFileThatLoadReads()
    {
        var recording = createRecording();

        recording.Save(file);

        File.ReadAllText(file).Should().Be(recording.ToJson());
        Recording.Load(file).ToJson().Should().Be(recording.ToJson());
    }

    [Fact]
    public void Parse_Should_AcceptAScriptWithoutExchanges()
    {
        var actual = Recording.Parse("""{ "format": "mtpr-provider-simulator-recording", "version": 1 }""");

        actual.Exchanges.Should().BeEmpty();
    }

    [Fact]
    public void ToolCalls_Should_BeTheFormOfTheRecordedRun_AndNoneForAScript()
    {
        RecordedExchange first = new() { Added = [new(ConversationMessage.User, "task")], Answer = SimulatedAnswer.Of("call") };
        RecordedExchange native = new() { Added = [new(ConversationMessage.Assistant, "call"), new(ConversationMessage.Tool, "<tool_result>")] };
        RecordedExchange offering = first with { OfferedTools = true };

        new Recording { Exchanges = [first, native] }.ToolCalls.Should().Be("native");
        new Recording { Exchanges = [first] }.ToolCalls.Should().Be("text");
        Recording.OfAnswers(SimulatedAnswer.Of("a")).ToolCalls.Should().BeNull();

        // A run whose request offered tools spoke the native form, also when it ended before a result of a call went back.
        new Recording { Exchanges = [offering] }.ToolCalls.Should().Be("native");
    }

    [Fact]
    public void ToJson_Should_MarkARequestThatOfferedTools_AndNoOtherOne()
    {
        RecordedExchange text = new() { Added = [new(ConversationMessage.User, "task")], Answer = SimulatedAnswer.Of("Done.") };
        var recording = new Recording { Exchanges = [text with { OfferedTools = true }, text with { Extends = 1 }] };

        var json = recording.ToJson();
        var read = Recording.Parse(json);

        json.Split("\"offeredTools\": true").Should().HaveCount(2, "only the request that offered tools is marked");
        read.Exchanges.Select(exchange => exchange.OfferedTools).Should().Equal(true, false);
        read.ToolCalls.Should().Be("native");
    }

    [Theory]
    [InlineData("{ not json", "The recording cannot be read: *")]
    [InlineData("""{ "format": "mtpr-provider-simulator-recording", "version": 1, "exchanges": null }""", "The recording cannot be read: *")]
    [InlineData("""{ "format": "mtpr-provider-simulator-recording", "version": 1, "exchanges": [{ "answer": { "failure": { "kind": "maybe" } } }] }""", "The recording cannot be read: *")]
    [InlineData("null", "The recording is empty.")]
    [InlineData("""{ "format": "something-else", "version": 1 }""", "The recording cannot be used: its format is 'something-else', and a recording of the provider simulator has the format 'mtpr-provider-simulator-recording'.")]
    [InlineData("""{ "version": 2 }""", "The recording cannot be used: it has the version 2, and this simulator reads the version 1.")]
    [InlineData("""{ "exchanges": [null] }""", "The recording cannot be used: exchange 1 has no answer.")]
    [InlineData("""{ "exchanges": [{ "answer": { "text": "a" } }, { "model": "m" }] }""", "The recording cannot be used: exchange 2 has no answer.")]
    [InlineData("""{ "exchanges": [{ "answer": {} }] }""", "The recording cannot be used: the answer of exchange 1 cannot be delivered. An answer needs a text or a failure.")]
    [InlineData("""{ "exchanges": [{ "extends": 0, "answer": { "text": "a" } }] }""", "The recording cannot be used: exchange 1 extends exchange 0, which does not come before it.")]
    [InlineData("""{ "exchanges": [{ "extends": 1, "answer": { "text": "a" } }] }""", "The recording cannot be used: exchange 1 extends exchange 1, which does not come before it.")]
    [InlineData("""{ "exchanges": [{ "answer": { "text": "a" } }, { "extends": 3, "answer": { "text": "a" } }] }""", "The recording cannot be used: exchange 2 extends exchange 3, which does not come before it.")]
    [InlineData("""{ "exchanges": [{ "added": [{ "role": "function", "text": "x" }], "answer": { "text": "a" } }] }""", "The recording cannot be used: exchange 1 has a message without one of the roles 'system', 'user', 'assistant', 'tool'.")]
    [InlineData("""{ "exchanges": [{ "added": [null], "answer": { "text": "a" } }] }""", "The recording cannot be used: exchange 1 has a message without one of the roles 'system', 'user', 'assistant', 'tool'.")]
    public void Parse_Should_SayWhyATextIsNoRecording(string json, string expected)
    {
        var actual = () => Recording.Parse(json);

        actual.Should().Throw<SimulatorException>().WithMessage(expected).Which.Problem.Should().Be(SimulatorProblem.Invalid);
    }

    [Fact]
    public void Parse_Should_AcceptAnExchangeThatExtendsAnEarlierOne()
    {
        var actual = Recording.Parse(
            """
            {
              "exchanges": [
                { "added": [{ "role": "user", "text": "a" }], "answer": { "text": "b" } },
                { "extends": 1, "added": [{ "role": "assistant", "text": "b" }], "answer": { "text": "c" } },
                { "extends": 1, "answer": { "text": "again" } }
              ]
            }
            """);

        actual.Exchanges.Select(exchange => exchange.Extends).Should().Equal(null, 1, 1);
    }

    private static Recording createRecording() =>
        new()
        {
            Run = "tour",
            Exchanges =
            [
                new()
                {
                    Provider = "openai",
                    Model = "gpt-4o",
                    Added =
                    [
                        new(ConversationMessage.System, "You are an agent.\nUse <tools> & \"quotes\"."),
                        new(ConversationMessage.User, "List the files."),
                    ],
                    Answer = SimulatedAnswer.Of("```tool_call\n{\"name\":\"list_directory\"}\n```"),
                },
                new()
                {
                    Provider = "openai",
                    Model = "gpt-4o",
                    Streamed = true,
                    Extends = 1,
                    Answer = SimulatedAnswer.Failing(FailureKind.Status, 503, retryAfterSeconds: 2),
                },
            ],
        };
}
