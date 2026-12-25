using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Evaluation.Providers;
using MTPR.Agent.Evaluation.Tests.TestDoubles;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Providers;

/// <summary>
/// What the calls of a provider leave in a recording. The provider is a real one, and the test answers its requests in place of the network.
/// </summary>
public sealed class RecordingLanguageModelTests : UnitTest, IDisposable
{
    private readonly Queue<Func<HttpResponseMessage>> responses = [];
    private readonly List<IDisposable> opened = [];
    private readonly RecordingLanguageModel model;

    public RecordingLanguageModelTests()
    {
        model = recorderOf("openai");
    }

    private static CancellationToken token => TestContext.Current.CancellationToken;

    private IReadOnlyList<RecordedExchange> exchanges => model.ToRecording("run-1").Exchanges;

    public void Dispose() => opened.ForEach(item => item.Dispose());

    [Theory]
    [InlineData("openai", "https://models.example/v1/", "gpt-test")]
    [InlineData("gapgpt", "https://models.example/gateway/openai/v1/", "deepseek-test")]
    [InlineData("local", "http://localhost:8080/", "a model of my own")]
    [InlineData("anthropic", "https://models.example/", "claude-test")]
    [InlineData("google", "https://models.example/gateway/gemini/", "a tuned model")]
    public async Task Recording_Should_ReadTheRequestsOfEveryProtocol_WhateverTheAddressOfTheServiceIs(string provider, string address, string name)
    {
        var recorder = recorderOf(provider, address);
        var complete = () => recorder.CompleteAsync(requestOf(system, task) with { Model = name }, token);

        answerWith(() => new(HttpStatusCode.ServiceUnavailable));
        await complete.Should().ThrowAsync<LanguageModelException>();

        recorder.ToRecording("run-1").Exchanges.Should().ContainSingle().Which.Should().BeEquivalentTo(new RecordedExchange
        {
            Provider = provider,
            Model = name,
            Added = [new(ConversationMessage.System, "You are an agent."), new(ConversationMessage.User, "Do it.")],
            Answer = SimulatedAnswer.Failing(FailureKind.Status, 503),
        });
    }

    [Fact]
    public async Task Recording_Should_HoldARequestThatTheProtocolDoesNotAllow_WithoutItsMessages()
    {
        // The temperature ends at one for this service, and the simulator refuses a higher one as the service does.
        var recorder = recorderOf("anthropic");
        var complete = () => recorder.CompleteAsync(requestOf(system, task) with { Temperature = 1.5 }, token);

        answerWith(() => new(HttpStatusCode.BadRequest));
        await complete.Should().ThrowAsync<LanguageModelException>();

        recorder.ToRecording("run-1").Exchanges.Should().ContainSingle().Which.Should().BeEquivalentTo(new RecordedExchange
        {
            Provider = "anthropic",
            Model = "gpt-test",
            Answer = SimulatedAnswer.Failing(FailureKind.Status, 400),
        });
    }

    [Fact]
    public async Task Recording_Should_HoldARequestAsWhatItAddsToAnEarlierOne()
    {
        answerWith(completionOf("Reading."), completionOf("A review."), completionOf("Done."));

        await model.CompleteAsync(requestOf(system, task), token);

        // The independent reviewer has a conversation of its own, and the run then goes on with the first one.
        await model.CompleteAsync(requestOf(new(ChatRole.System, "You review."), new(ChatRole.User, "Review it.")), token);
        await model.CompleteAsync(requestOf(system, task, new(ChatRole.Assistant, "Reading."), new(ChatRole.User, "Go on.")), token);

        var actual = model.ToRecording("run-7");

        actual.Run.Should().Be("run-7");
        actual.Exchanges.Should().HaveCount(3);
        actual.Exchanges[0].Should().BeEquivalentTo(new RecordedExchange
        {
            Provider = "openai",
            Model = "gpt-test",
            Added = [new(ConversationMessage.System, "You are an agent."), new(ConversationMessage.User, "Do it.")],
            Answer = SimulatedAnswer.Of("Reading."),
        });
        actual.Exchanges[1].Extends.Should().BeNull();
        actual.Exchanges[2].Extends.Should().Be(1);
        actual.Exchanges[2].Added.Should().Equal(new ConversationMessage(ConversationMessage.Assistant, "Reading."), new ConversationMessage(ConversationMessage.User, "Go on."));
    }

    [Fact]
    public async Task Recording_Should_ExtendTheLongestConversation_AndTheLatestOfEquallyLongOnes()
    {
        answerWith([.. Enumerable.Repeat(completionOf("ok"), 5)]);

        await model.CompleteAsync(requestOf(system, task), token);
        await model.CompleteAsync(requestOf(system, task, new(ChatRole.Assistant, "ok")), token);
        await model.CompleteAsync(requestOf(system, task), token);
        await model.CompleteAsync(requestOf(system, task, new(ChatRole.Assistant, "ok"), new(ChatRole.User, "Go on.")), token);
        await model.CompleteAsync(requestOf(system, task, new(ChatRole.User, "Now!")), token);

        // The third request is the first one again, and the last one goes on with the third, which is the later of the two.
        exchanges.Select(exchange => (exchange.Extends, exchange.Added.Count)).Should().Equal((null, 2), (1, 1), (1, 0), (2, 1), (3, 1));
    }

    [Fact]
    public async Task Recording_Should_KeepTheCallsOfTheModel_WithTheirIdentifiers()
    {
        answerWith(json("""
            {
              "choices": [
                {
                  "message": {
                    "role": "assistant",
                    "content": "I read it.",
                    "tool_calls": [ { "id": "call_00_kQ7", "type": "function", "function": { "name": "read_file", "arguments": "{\"path\": \"a.md\"}" } } ]
                  },
                  "finish_reason": "tool_calls"
                }
              ]
            }
            """));

        var response = await model.CompleteAsync(requestOf(system, task) with { Tools = [new("read_file", "Reads a file.", JsonElement.Parse("""{"type":"object"}"""))] }, token);

        response.ToolCalls.Should().ContainSingle();
        exchanges[0].OfferedTools.Should().BeTrue();
        exchanges[0].Answer.Should().Be(SimulatedAnswer.Of(
            "I read it.\n\n```tool_call\n{\"id\":\"call_00_kQ7\",\"name\":\"read_file\",\"arguments\":{\"path\":\"a.md\"}}\n```"));
    }

    [Theory]
    [InlineData("stop", AnswerFinish.Stop)]
    [InlineData("length", AnswerFinish.Length)]
    [InlineData("content_filter", AnswerFinish.Filter)]
    [InlineData("something_new", AnswerFinish.Stop)]
    public async Task Recording_Should_SayWhyAnAnswerEnds(string reason, AnswerFinish expected)
    {
        answerWith(completionOf("Text.", reason));

        await model.CompleteAsync(requestOf(system, task), token);

        exchanges[0].Answer.Should().Be(SimulatedAnswer.Of("Text.", expected));
    }

    [Theory]
    [InlineData(400, null, null)]
    [InlineData(429, 1.2, 2)]
    [InlineData(503, 0.0, 0)]
    public async Task Recording_Should_KeepTheStatusOfAFailure_AndTheWaitThatTheServiceAsksFor(int status, double? wait, int? expected)
    {
        var inner = Substitute.For<ILanguageModel>();
        LanguageModelException failure = new("The service is busy.", status, wait is { } seconds ? TimeSpan.FromSeconds(seconds) : null);

        // A recording knows whole seconds, and the wait of the replay is not shorter than the one that the service asked for.
        (await failureOfAsync(inner, failure)).Should().Be(new SimulatedFailure { Kind = FailureKind.Status, Status = status, RetryAfterSeconds = expected });
    }

    [Fact]
    public async Task Recording_Should_TellAnAnswerThatCannotBeRead_FromAConnectionThatBroke()
    {
        // The provider says what is wrong with an answer: it is no JSON, or it holds no text at all.
        answerWith(json("<html>"), json("""{ "choices": [] }"""), () => throw new HttpRequestException("The connection was reset."));

        for (var call = 0; call < 3; call++)
        {
            var complete = () => model.CompleteAsync(requestOf(system, task), token);

            await complete.Should().ThrowAsync<Exception>();
        }

        exchanges.Select(exchange => exchange.Answer!.Failure!.Kind).Should().Equal(FailureKind.Unreadable, FailureKind.Unreadable, FailureKind.Disconnect);

        // The provider sent the same request three times.
        exchanges.Select(exchange => (exchange.Extends, exchange.Added.Count)).Should().Equal((null, 2), (1, 0), (2, 0));
    }

    [Theory]
    [InlineData(302)]
    [InlineData(600)]
    public async Task Recording_Should_HoldAFailureWithAStatusThatNoServiceReports_AsABrokenConnection(int status)
    {
        var inner = Substitute.For<ILanguageModel>();

        (await failureOfAsync(inner, new LanguageModelException("Moved.", status))).Should().Be(new SimulatedFailure { Kind = FailureKind.Disconnect });
    }

    [Fact]
    public async Task Recording_Should_HoldACallThatWasStopped_AsABrokenConnection()
    {
        var inner = Substitute.For<ILanguageModel>();

        (await failureOfAsync(inner, new OperationCanceledException())).Should().Be(new SimulatedFailure { Kind = FailureKind.Disconnect });
    }

    [Fact]
    public async Task Recording_Should_HoldACallThatSentNoRequestOfTheProtocol_WithoutMessages()
    {
        var inner = Substitute.For<ILanguageModel>();

        inner.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>()).Returns(new LanguageModelResponse("ok", FinishReason.Stop, null));

        var recorder = recorderOf(inner);

        await recorder.CompleteAsync(requestOf(system, task), token);
        await recorder.CompleteAsync(requestOf(system, task), token);

        // Nothing is known of the requests, so the second one does not continue the first one.
        recorder.ToRecording("run-1").Exchanges.Should().HaveCount(2).And.OnlyContain(exchange =>
            exchange.Extends == null && exchange.Added.Count == 0 && !exchange.OfferedTools && exchange.Model == "gpt-test");
    }

    [Fact]
    public async Task Restart_Should_ForgetTheCallsOfTheRunBefore()
    {
        answerWith(completionOf("first"), completionOf("second"));

        await model.CompleteAsync(requestOf(system, task), token);
        var before = model.ToRecording("run-1");

        model.Restart();
        exchanges.Should().BeEmpty();

        await model.CompleteAsync(requestOf(system, task), token);

        // The same request starts the conversation of the second run, and the recording of the first run stays as it was.
        exchanges.Should().ContainSingle().Which.Extends.Should().BeNull();
        exchanges[0].Added.Should().HaveCount(2);
        before.Exchanges.Should().ContainSingle().Which.Answer!.Text.Should().Be("first");
    }

    [Fact]
    public async Task Stream_Should_PassThrough_WithoutARecording()
    {
        var inner = Substitute.For<ILanguageModel>();
        LanguageModelRequest request = requestOf(system, task);

        inner.StreamAsync(request, token).Returns(new[] { new LanguageModelChunk("a"), new LanguageModelChunk("b") }.ToAsyncEnumerable());

        var recorder = recorderOf(inner);
        List<string> actual = [];

        await foreach (var chunk in recorder.StreamAsync(request, token))
        {
            actual.Add(chunk.ContentDelta);
        }

        actual.Should().Equal("a", "b");
        recorder.ToRecording("run-1").Exchanges.Should().BeEmpty();
    }

    [Fact]
    public async Task Complete_Should_RefuseACallWithoutARequest()
    {
        var complete = () => model.CompleteAsync(null!, token);

        await complete.Should().ThrowAsync<ArgumentNullException>();
        exchanges.Should().BeEmpty();
    }

    private static ChatMessage system { get; } = new(ChatRole.System, "You are an agent.");

    private static ChatMessage task { get; } = new(ChatRole.User, "Do it.");

    private static LanguageModelRequest requestOf(params ChatMessage[] messages) => new("gpt-test", messages, null, null);

    private static Func<HttpResponseMessage> json(string body) =>
        () => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static Func<HttpResponseMessage> completionOf(string content, string reason = "stop") =>
        json($$"""{ "choices": [ { "message": { "role": "assistant", "content": "{{content}}" }, "finish_reason": "{{reason}}" } ] }""");

    private RecordingLanguageModel recorderOf(string provider, string address = "https://models.example/api/v1/")
    {
        var profile = ProviderCatalog.ProfileOf(provider);
        var requests = readerOf(profile, new(address));
        HttpClient http = new(requests) { BaseAddress = new(address) };

        opened.Add(http);

        return new(ProviderCatalog.Create(provider, http, "sk-live-0123456789"), profile, requests);
    }

    /// <returns>A recorder of a provider that sends no request, so that nothing is known of what it was asked.</returns>
    private RecordingLanguageModel recorderOf(ILanguageModel inner) =>
        new(inner, ProviderProfile.OpenAi, readerOf(ProviderProfile.OpenAi, new("https://models.example/")));

    private RequestReader readerOf(ProviderProfile profile, Uri address)
    {
        RequestReader requests = new(profile, address, new StubHttpHandler((_, _) => Task.FromResult(responses.Dequeue()())));

        opened.Add(requests);

        return requests;
    }

    private void answerWith(params Func<HttpResponseMessage>[] answers)
    {
        foreach (var answer in answers)
        {
            responses.Enqueue(answer);
        }
    }

    /// <returns>The failure in the recording of a call whose provider throws an exception. The caller of the provider gets the exception itself.</returns>
    private async Task<SimulatedFailure?> failureOfAsync(ILanguageModel inner, Exception exception)
    {
        inner.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>()).Returns<LanguageModelResponse>(_ => throw exception);

        var recorder = recorderOf(inner);
        var complete = () => recorder.CompleteAsync(requestOf(system, task), token);

        (await complete.Should().ThrowAsync<Exception>()).Which.Should().BeSameAs(exception);

        return recorder.ToRecording("run-1").Exchanges.Should().ContainSingle().Which.Answer!.Failure;
    }
}
