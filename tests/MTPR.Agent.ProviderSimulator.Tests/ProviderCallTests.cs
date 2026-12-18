using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// Every provider of the agent calls the simulator through its real HTTP code, and reads the answer as it reads the answer of its service.
/// </summary>
public sealed class ProviderCallTests : SimulatorTest
{
    private const string answerText = "Hello from the simulator.\nA second line with \u0633\u0644\u0627\u0645 and <tags> & \"quotes\".";

    private static readonly LanguageModelRequest request = RequestOf("model-x", (ChatRole.System, "Be brief."), (ChatRole.User, "Say hello."));

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task CompleteAsync_Should_GetTheAnswerOfTheResponder_InTheFormatOfTheProvider(string provider)
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProfileOf(provider));

        var call = model.CompleteAsync(request, Token);
        var waiting = await AnswerNextAsync(client, SimulatedAnswer.Of(answerText));
        var actual = await call;

        actual.Content.Should().Be(answerText);
        actual.FinishReason.Should().Be(FinishReason.Stop);

        // 9 and 10 characters of the request are 19 characters, which count as 5 tokens; the answer counts in the same way.
        actual.Usage.Should().Be(new TokenUsage(5, (answerText.Length + 3) / 4));

        // The responder saw the conversation as the agent sent it, whatever the protocol does with the instructions.
        waiting.Provider.Should().Be(provider);
        waiting.Model.Should().Be("model-x");
        waiting.Streamed.Should().BeFalse();
        waiting.State.Should().Be(ExchangeStates.Waiting);
        waiting.Run.Should().Be(simulator.Run);
        waiting.Sequence.Should().Be(1);
        waiting.Extends.Should().BeNull();
        waiting.Messages.Should().Equal(SystemMessage("Be brief."), UserMessage("Say hello."));
        waiting.Added.Should().Equal(waiting.Messages);
        waiting.PromptTokens.Should().Be(5);

        var stored = await client.ExchangeAsync(waiting.Id, Token);

        stored.State.Should().Be(ExchangeStates.Answered);
        stored.Answer.Should().Be(SimulatedAnswer.Of(answerText));
        stored.AnsweredBy.Should().Be(AnswerSources.Responder);
        stored.CompletionTokens.Should().Be(actual.Usage!.CompletionTokens);
        stored.AnsweredAt.Should().NotBeNull();
        (await client.WaitingAsync(Token)).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task StreamAsync_Should_GetTheAnswerInChunks_InTheFormatOfTheProvider(string provider)
    {
        var simulator = await StartAsync(Options with { StreamChunkCharacters = 16, StreamDelay = TimeSpan.FromMilliseconds(1) });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProfileOf(provider));

        var stream = CollectAsync(model.StreamAsync(request, Token));
        var waiting = await AnswerNextAsync(client, SimulatedAnswer.Of(answerText));
        var actual = await stream;

        string.Concat(actual.Select(chunk => chunk.ContentDelta)).Should().Be(answerText);
        actual.Count(chunk => chunk.ContentDelta.Length > 0).Should().Be((answerText.Length + 15) / 16);
        actual.Where(chunk => chunk.FinishReason is not null).Should().ContainSingle().Which.FinishReason.Should().Be(FinishReason.Stop);
        actual[^1].FinishReason.Should().Be(FinishReason.Stop);
        waiting.Streamed.Should().BeTrue();
        waiting.Messages.Should().HaveCount(2);
        (await client.ExchangeAsync(waiting.Id, Token)).CompletionTokens.Should().Be((answerText.Length + 3) / 4);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Providers_Should_GetTheCallsOfAnAnswer_InTheNativeFormOfTheirProtocol(string provider)
    {
        const string calling = "Listing.\n\n```tool_call\n{\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}\n```";
        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of(calling), SimulatedAnswer.Of(calling)) });
        var model = ModelOf(simulator, ProfileOf(provider));
        var withTools = request with { Tools = [new ToolDefinition("list_directory", "Lists a directory.", JsonElement.Parse("""{"type":"object"}"""))] };

        var complete = await model.CompleteAsync(withTools, Token);
        var streamed = await CollectAsync(model.StreamAsync(withTools, Token));

        // The answer of a recording is text; a request that offers tools gets its blocks as calls of the protocol, complete or streamed.
        complete.Content.Should().Be("Listing.");
        complete.FinishReason.Should().Be(FinishReason.ToolCalls);
        complete.ToolCalls.Should().Equal(new NativeToolCall("call_1_1", "list_directory", """{"path":"."}"""));
        string.Concat(streamed.Select(chunk => chunk.ContentDelta)).Should().Be("Listing.");
        ToolCallDelta.Assemble(streamed.SelectMany(chunk => chunk.ToolCalls)).Should().Equal(new NativeToolCall("call_2_1", "list_directory", """{"path":"."}"""));

        // A stream ends as the complete answer does, in every protocol.
        streamed.Where(chunk => chunk.FinishReason is not null).Should().ContainSingle().Which.FinishReason.Should().Be(FinishReason.ToolCalls);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task StreamAsync_Should_EndAtOnce_When_TheAnswerIsEmpty(string provider)
    {
        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of(string.Empty)) });
        var model = ModelOf(simulator, ProfileOf(provider));

        var actual = await CollectAsync(model.StreamAsync(request, Token));

        string.Concat(actual.Select(chunk => chunk.ContentDelta)).Should().BeEmpty();
        actual[^1].FinishReason.Should().Be(FinishReason.Stop);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Providers_Should_ReadTheReasonOfTheEnd(string provider)
    {
        var simulator = await StartAsync(Options with
        {
            Replay = Recording.OfAnswers(
                SimulatedAnswer.Of("cut off", AnswerFinish.Length),
                SimulatedAnswer.Of("withheld", AnswerFinish.Filter),
                SimulatedAnswer.Of("cut off", AnswerFinish.Length),
                SimulatedAnswer.Of("withheld", AnswerFinish.Filter)),
        });
        var model = ModelOf(simulator, ProfileOf(provider));

        (await model.CompleteAsync(request, Token)).FinishReason.Should().Be(FinishReason.Length);
        (await model.CompleteAsync(request, Token)).FinishReason.Should().Be(FinishReason.ContentFilter);
        (await CollectAsync(model.StreamAsync(request, Token)))[^1].FinishReason.Should().Be(FinishReason.Length);
        (await CollectAsync(model.StreamAsync(request, Token)))[^1].FinishReason.Should().Be(FinishReason.ContentFilter);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Providers_Should_GetAnAnswerThatIsCutOffAtTheTokenLimitOfTheRequest(string provider)
    {
        const string longAnswer = "0123456789012345678901234567890123456789";

        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of(longAnswer), SimulatedAnswer.Of(longAnswer), SimulatedAnswer.Of("short")) });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProfileOf(provider));
        var limited = request with { MaxOutputTokens = 3, Temperature = 0.5 };

        var complete = await model.CompleteAsync(limited, Token);
        var streamed = await CollectAsync(model.StreamAsync(limited, Token));
        var fitting = await model.CompleteAsync(limited, Token);

        // Three tokens are twelve characters.
        complete.Content.Should().Be("012345678901");
        complete.FinishReason.Should().Be(FinishReason.Length);
        complete.Usage!.CompletionTokens.Should().Be(3);
        string.Concat(streamed.Select(chunk => chunk.ContentDelta)).Should().Be("012345678901");
        streamed[^1].FinishReason.Should().Be(FinishReason.Length);
        fitting.Content.Should().Be("short");
        fitting.FinishReason.Should().Be(FinishReason.Stop);

        // The store keeps the answer as it was given, and counts what was delivered.
        var stored = (await client.ExchangesAsync(simulator.Run, Token))[0];

        stored.Answer!.Text.Should().Be(longAnswer);
        stored.CompletionTokens.Should().Be(3);
    }

    [Theory]
    [InlineData("openai", 401)]
    [InlineData("gapgpt", 401)]
    [InlineData("openai-compatible", 401)]
    [InlineData("anthropic", 401)]
    [InlineData("google", 403)]
    public async Task Providers_Should_BeRejected_When_TheySendNoKey(string provider, int status)
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProfileOf(provider), key: string.Empty);

        var complete = () => model.CompleteAsync(request, Token);
        var stream = () => CollectAsync(model.StreamAsync(request, Token));

        (await complete.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(status);
        (await stream.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(status);

        // A request that the service would reject is no exchange.
        (await client.RunsAsync(Token)).Should().ContainSingle().Which.Exchanges.Should().Be(0);
    }

    [Fact]
    public async Task LocalServer_Should_AnswerWithoutAKey()
    {
        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of("No key was needed.")) });
        var model = ModelOf(simulator, ProviderProfile.Local);

        var actual = await model.CompleteAsync(request, Token);

        actual.Content.Should().Be("No key was needed.");
    }

    [Fact]
    public async Task Simulator_Should_NotKeepTheKeyOfAProvider()
    {
        StringWriter log = new();
        var options = Options with { Output = log, Replay = Recording.OfAnswers([.. Enumerable.Repeat(SimulatedAnswer.Of("ok"), 8)]) };
        var simulator = await StartAsync(options);
        var client = ClientOf(simulator);

        foreach (var profile in ProviderProfile.All)
        {
            await ModelOf(simulator, profile).CompleteAsync(request, Token);
        }

        // The Gemini API also takes the key in the address, and a rejected request carries a key as well.
        var google = HttpOf(simulator, ProviderProfile.Google);

        using var inAddress = await google.PostAsync(
            $"models/gemini:generateContent?key={ProviderKey}",
            new StringContent("""{ "contents": [{ "parts": [{ "text": "Hi" }] }] }""", Encoding.UTF8, "application/json"),
            Token);
        using var rejected = await google.PostAsync($"models/gemini:generateContent?key={ProviderKey}", new StringContent("{}"), Token);

        inAddress.StatusCode.Should().Be(HttpStatusCode.OK);
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var exported = (await client.ExportAsync(simulator.Run, Token)).ToJson();
        var exchanges = JsonSerializer.Serialize(await client.ExchangesAsync(simulator.Run, Token));
        var endpoint = await File.ReadAllTextAsync(simulator.DatabasePath + ".endpoint", Token);

        await simulator.DisposeAsync();

        // Latin-1 keeps every byte of the database, so a key in any text column would be found.
        var database = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(simulator.DatabasePath, Token));

        database.Should().Contain("Say hello.").And.NotContain(ProviderKey);
        exported.Should().Contain("Say hello.").And.NotContain(ProviderKey);
        exchanges.Should().Contain("Say hello.").And.NotContain(ProviderKey);
        endpoint.Should().NotContain(ProviderKey);
        log.ToString().Should().Contain("Rejected a request to 'google' with the status 400").And.NotContain(ProviderKey);
    }

    [Theory]
    [InlineData("openai", "v1/unknown", 404, "invalid_request_error")]
    [InlineData("anthropic", "v1/unknown", 404, "not_found_error")]
    [InlineData("google", "v1beta/models/gemini:unknown", 404, "NOT_FOUND")]
    public async Task Simulator_Should_RejectAnotherPath_InTheErrorFormatOfTheProvider(string provider, string path, int status, string expected)
    {
        var simulator = await StartAsync();
        var http = Track(new HttpClient { BaseAddress = simulator.Address });

        using var response = await http.PostAsync($"{provider}/{path}", new StringContent("{}"), Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        ((int)response.StatusCode).Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        body.Should().Contain(expected).And.Contain("is not a path of this API.");
    }

    [Fact]
    public async Task Simulator_Should_StreamAListOfResponses_When_TheGenerateContentRequestDoesNotAskForEvents()
    {
        var simulator = await StartAsync(Options with { StreamChunkCharacters = 5, Replay = Recording.OfAnswers(SimulatedAnswer.Of("Hello, world!")) });
        var http = HttpOf(simulator, ProviderProfile.Google);

        using HttpRequestMessage message = new(HttpMethod.Post, "models/gemini-2.5-flash:streamGenerateContent")
        {
            Content = new StringContent("""{ "contents": [{ "parts": [{ "text": "Hi" }] }] }""", Encoding.UTF8, "application/json"),
        };

        message.Headers.Add("x-goog-api-key", ProviderKey);

        using var response = await http.SendAsync(message, Token);
        var actual = JsonElement.Parse(await response.Content.ReadAsStringAsync(Token));

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        actual.EnumerateArray().Select(part => part.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString())
            .Should().Equal("Hello", ", wor", "ld!", string.Empty);
        actual[3].GetProperty("candidates")[0].GetProperty("finishReason").GetString().Should().Be("STOP");
    }

    [Fact]
    public async Task Simulator_Should_SendTheUsageAtTheEndOfAChatStream_When_TheRequestAsksForIt()
    {
        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of("Hello")) });
        var http = HttpOf(simulator, ProviderProfile.OpenAi);

        using HttpRequestMessage message = new(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(
                """{ "model": "gpt-4o", "messages": [{ "role": "user", "content": "Hi" }], "stream": true, "stream_options": { "include_usage": true } }""",
                Encoding.UTF8,
                "application/json"),
        };

        message.Headers.Authorization = new("Bearer", ProviderKey);

        using var response = await http.SendAsync(message, Token);
        var lines = (await response.Content.ReadAsStringAsync(Token)).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        response.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");
        response.Headers.CacheControl!.NoCache.Should().BeTrue();
        lines[^1].Should().Be("data: [DONE]");
        JsonElement.Parse(lines[^2]["data: ".Length..]).GetProperty("usage").GetRawText()
            .Should().Be("""{"prompt_tokens":1,"completion_tokens":2,"total_tokens":3}""");
    }
}
