using System.Diagnostics;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// The simulator answers like a provider that is busy or broken. The providers of the agent turn every failure into what they turn
/// the failure of their service into, and the recovery of M12 tries again what can pass and gives up what cannot.
/// </summary>
public sealed class FailureTests : AgentSimulatorTest
{
    private static readonly LanguageModelRequest request = RequestOf("model-x", (ChatRole.User, "Say hello."));

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Status_Should_ReachTheProviderAsAFailureWithThatStatus(string provider)
    {
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Status, 503), SimulatedAnswer.Failing(FailureKind.Status, 404));
        var model = ModelOf(simulator, ProfileOf(provider));

        var complete = () => model.CompleteAsync(request, Token);
        var stream = () => CollectAsync(model.StreamAsync(request, Token));

        var busy = (await complete.Should().ThrowAsync<LanguageModelException>()).Which;

        busy.StatusCode.Should().Be(503);
        busy.RetryAfter.Should().BeNull();
        (await stream.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(404);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Status_Should_ReachTheProviderWithWhatTheServiceSaysAboutIt(string provider)
    {
        // Every protocol describes a failure in an error object of its own form. The provider reads the message from it.
        const string said = "The model 'model-x' does not exist or you do not have access to it.";

        SimulatedAnswer unknownModel = new() { Failure = new() { Kind = FailureKind.Status, Status = 404, Message = said } };
        var simulator = await startAsync(unknownModel, unknownModel);
        var model = ModelOf(simulator, ProfileOf(provider));

        var complete = () => model.CompleteAsync(request, Token);
        var stream = () => CollectAsync(model.StreamAsync(request, Token));

        (await complete.Should().ThrowAsync<LanguageModelException>()).Which.Message.Should().EndWith($" request failed with status 404: {said}");
        (await stream.Should().ThrowAsync<LanguageModelException>()).Which.Message.Should().EndWith($" request failed with status 404: {said}");
    }

    [Theory]
    [InlineData("openai")]
    [InlineData("gapgpt")]
    [InlineData("openai-compatible")]
    [InlineData("local")]
    [InlineData("anthropic")]
    public async Task AskedWait_Should_ReachTheProviderInTheRetryAfterHeader(string provider)
    {
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 7));
        var model = ModelOf(simulator, ProfileOf(provider));

        var actual = () => model.CompleteAsync(request, Token);

        var failure = (await actual.Should().ThrowAsync<LanguageModelException>()).Which;

        failure.StatusCode.Should().Be(429);
        failure.RetryAfter.Should().Be(TimeSpan.FromSeconds(7));
    }

    [Fact]
    public async Task AskedWait_Should_BeInTheBodyOfTheError_ForGoogle_WhereTheProviderOfTheAgentDoesNotReadIt()
    {
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 7), SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 7));
        var model = ModelOf(simulator, ProviderProfile.Google);
        var http = HttpOf(simulator, ProviderProfile.Google);

        var actual = () => model.CompleteAsync(request, Token);

        // The Gemini reference documents the wait as a RetryInfo detail of the error. The provider of the agent reads the header only.
        var failure = (await actual.Should().ThrowAsync<LanguageModelException>()).Which;

        failure.StatusCode.Should().Be(429);
        failure.RetryAfter.Should().BeNull();

        using HttpRequestMessage message = new(HttpMethod.Post, "models/gemini:generateContent")
        {
            Content = new StringContent("""{ "contents": [{ "parts": [{ "text": "Hi" }] }] }""", Encoding.UTF8, "application/json"),
        };

        message.Headers.Add("x-goog-api-key", ProviderKey);

        using var response = await http.SendAsync(message, Token);
        var error = JsonElement.Parse(await response.Content.ReadAsStringAsync(Token)).GetProperty("error");

        response.Headers.RetryAfter.Should().BeNull();
        error.GetProperty("status").GetString().Should().Be("RESOURCE_EXHAUSTED");
        error.GetProperty("details")[0].GetProperty("retryDelay").GetString().Should().Be("7s");
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task UnreadableAnswer_Should_FailTheProviderWhenItReadsTheBody(string provider)
    {
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Unreadable), SimulatedAnswer.Failing(FailureKind.Unreadable));
        var model = ModelOf(simulator, ProfileOf(provider));

        var complete = () => model.CompleteAsync(request, Token);
        var stream = () => CollectAsync(model.StreamAsync(request, Token));

        await complete.Should().ThrowAsync<JsonException>();
        await stream.Should().ThrowAsync<JsonException>();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task BrokenConnection_Should_FailACompleteCallAsARequestThatWasNotAnswered(string provider)
    {
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Disconnect));
        var model = ModelOf(simulator, ProfileOf(provider));

        var actual = () => model.CompleteAsync(request, Token);

        var failure = (await actual.Should().ThrowAsync<LanguageModelException>()).Which;

        failure.StatusCode.Should().BeNull();
        failure.InnerException.Should().BeOfType<HttpRequestException>();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task BrokenConnection_Should_EndAStreamAfterItsFirstChunks(string provider)
    {
        const string text = "0123456789abcdefghijABCDEFGHIJ";

        var options = Options with
        {
            StreamChunkCharacters = 10,
            Replay = Recording.OfAnswers(
                new SimulatedAnswer { Text = text, Failure = new() { Kind = FailureKind.Disconnect, AfterChunks = 2 } },
                new SimulatedAnswer { Text = text, Failure = new() { Kind = FailureKind.Disconnect } },
                new SimulatedAnswer { Failure = new() { Kind = FailureKind.Disconnect, AfterChunks = 0 } }),
        };
        var simulator = await StartAsync(options);
        var model = ModelOf(simulator, ProfileOf(provider));

        (await readUntilItBreaksAsync(model.StreamAsync(request, Token))).Should().Be("0123456789abcdefghij");
        (await readUntilItBreaksAsync(model.StreamAsync(request, Token))).Should().Be("0123456789");
        (await readUntilItBreaksAsync(model.StreamAsync(request, Token))).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task TooLongRequest_Should_BeRefusedAsARequestThatCannotBeRepeated(string provider)
    {
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.TooLong));
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProfileOf(provider));

        var actual = () => model.CompleteAsync(request, Token);

        (await actual.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(400);
        (await client.ExchangesAsync(simulator.Run, Token)).Should().ContainSingle().Which.CompletionTokens.Should().Be(0);
    }

    [Theory]
    [InlineData("openai", "This model's maximum context length is 8 tokens. However, your messages resulted in 10 tokens.")]
    [InlineData("anthropic", "prompt is too long: 10 tokens > 8 maximum")]
    [InlineData("google", "The input token count (10) exceeds the maximum number of tokens allowed (8).")]
    public async Task RequestBeyondTheContextOfTheSimulatedModel_Should_BeRefusedWithoutAResponder(string provider, string expected)
    {
        var simulator = await StartAsync(Options with { ContextTokens = 8 });
        var client = ClientOf(simulator);
        var profile = ProfileOf(provider);
        var model = ModelOf(simulator, profile);
        var fitting = RequestOf("model-x", (ChatRole.User, new string('a', 32)));
        var tooLong = RequestOf("model-x", (ChatRole.User, new string('a', 33)), (ChatRole.Assistant, "ok"), (ChatRole.User, "more"));

        // Eight tokens fit and wait for a responder; ten tokens do not reach one.
        var accepted = model.CompleteAsync(fitting, Token);

        await AnswerNextAsync(client, SimulatedAnswer.Of("It fits."));
        (await accepted).Content.Should().Be("It fits.");

        var refused = () => model.CompleteAsync(tooLong, Token);

        (await refused.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(400);

        var stored = (await client.ExchangesAsync(simulator.Run, Token))[1];

        stored.State.Should().Be(ExchangeStates.Answered);
        stored.AnsweredBy.Should().Be(AnswerSources.Simulator);
        stored.Answer.Should().Be(SimulatedAnswer.Failing(FailureKind.TooLong));
        stored.Note.Should().Be("The request has about 10 tokens, and the context of the simulated model has 8.");
        stored.PromptTokens.Should().Be(10);
        (await client.WaitingAsync(Token)).Should().BeEmpty();

        // The refusal names the numbers in the words of the service.
        using var response = await HttpOf(simulator, profile).SendAsync(rawRequest(profile, new string('a', 40)), Token);

        ((int)response.StatusCode).Should().Be(400);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain(expected);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task LateAnswer_Should_OutlastThePatienceOfTheProvider(string provider)
    {
        var simulator = await startAsync(SimulatedAnswer.Of("too late") with { DelayMilliseconds = 60_000 }, SimulatedAnswer.Of("in time") with { DelayMilliseconds = 20 });
        var client = ClientOf(simulator);
        var impatient = ModelOf(simulator, ProfileOf(provider), timeout: TimeSpan.FromMilliseconds(300));
        var patient = ModelOf(simulator, ProfileOf(provider));

        var late = () => impatient.CompleteAsync(request, Token);

        await late.Should().ThrowAsync<OperationCanceledException>();
        (await patient.CompleteAsync(request, Token)).Content.Should().Be("in time");
        (await client.ExchangesAsync(simulator.Run, Token)).Select(exchange => exchange.State).Should().AllBe(ExchangeStates.Answered);
    }

    [Theory]
    [MemberData(nameof(RecoveredFailures))]
    public async Task Agent_Should_TryAgainAfterAFailureThatCanPass(string provider, string failure)
    {
        await CreateWorkspaceAsync();

        // Only the answer that comes too late needs a provider without patience. Its second attempt has the same two seconds, which is plenty.
        var simulator = await startAsync(failureOf(failure), SimulatedAnswer.Of(FinalAnswer));
        var client = ClientOf(simulator);
        var runner = CreateRunner(ModelOf(simulator, ProfileOf(provider), timeout: failure == "late" ? TimeSpan.FromSeconds(2) : null));

        var actual = await runner.RunAsync(new AgentTask(Task), Token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be(FinalAnswer);
        actual.Report!.ModelCalls.Should().Be(1);
        actual.Report.ModelRetries.Should().Be(1);

        // The agent sent the same request again: the second exchange adds nothing to the first.
        var exchanges = await client.ExchangesAsync(simulator.Run, Token);

        exchanges.Should().HaveCount(2);
        exchanges[1].Extends.Should().Be(1);
        exchanges[1].Added.Should().BeEmpty();
        exchanges[1].ConversationHash.Should().Be(exchanges[0].ConversationHash);
    }

    [Theory]
    [MemberData(nameof(LastingFailures))]
    public async Task Agent_Should_GiveUpAfterAFailureThatWouldHappenAgain(string provider, string failure, int status)
    {
        await CreateWorkspaceAsync();

        var simulator = await startAsync(failureOf(failure), SimulatedAnswer.Of(FinalAnswer));
        var client = ClientOf(simulator);
        var runner = CreateRunner(ModelOf(simulator, ProfileOf(provider)));

        var actual = await runner.RunAsync(new AgentTask(Task), Token);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Contain($" request failed with status {status}: ");
        actual.Report!.ModelRetries.Should().Be(0);
        (await client.ExchangesAsync(simulator.Run, Token)).Should().ContainSingle();
    }

    [Theory]
    [InlineData("openai")]
    [InlineData("anthropic")]
    public async Task Agent_Should_WaitAsLongAsTheProviderAsks(string provider)
    {
        await CreateWorkspaceAsync();

        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 1), SimulatedAnswer.Of(FinalAnswer));
        var runner = CreateRunner(ModelOf(simulator, ProfileOf(provider)));
        var watch = Stopwatch.StartNew();

        var actual = await runner.RunAsync(new AgentTask(Task), Token);

        // The own wait of the agent after a first failure is ten milliseconds here, so a second was the wait that the provider asked for.
        watch.Elapsed.Should().BeGreaterThan(TimeSpan.FromMilliseconds(900));
        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Report!.ModelRetries.Should().Be(1);
    }

    [Fact]
    public async Task Agent_Should_NotWaitAsLongAsGoogleAsks_BecauseItsProviderDoesNotReadTheWait()
    {
        await CreateWorkspaceAsync();

        // More patience than the host has: a provider that reads the wait gives up, as the other protocols show in the test above this one.
        var simulator = await startAsync(SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 3600), SimulatedAnswer.Of(FinalAnswer));
        var runner = CreateRunner(ModelOf(simulator, ProviderProfile.Google));

        var actual = await runner.RunAsync(new AgentTask(Task), Token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Report!.ModelRetries.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Agent_Should_GiveUpAfterItsLastAttempt(string provider)
    {
        await CreateWorkspaceAsync();

        var simulator = await startAsync([.. Enumerable.Repeat(SimulatedAnswer.Failing(FailureKind.Status, 503), 3), SimulatedAnswer.Of(FinalAnswer)]);
        var client = ClientOf(simulator);
        var runner = CreateRunner(ModelOf(simulator, ProfileOf(provider)));

        var actual = await runner.RunAsync(new AgentTask(Task), Token);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().EndWith(" request failed with status 503: The provider simulator was asked to fail this call.");
        actual.Report!.ModelRetries.Should().Be(2);
        (await client.ExchangesAsync(simulator.Run, Token)).Should().HaveCount(3);
    }

    public static TheoryData<string, string> RecoveredFailures()
    {
        TheoryData<string, string> data = [];

        foreach (var provider in ProviderProfile.All)
        {
            foreach (var failure in new[] { "overloaded", "rate-limited", "server-error", "unreadable", "disconnect" })
            {
                data.Add(provider.Name, failure);
            }
        }

        // The patience of a provider is the timeout of its HTTP client, which is the same code for every provider of a protocol.
        foreach (var provider in new[] { ProviderProfile.OpenAi, ProviderProfile.Anthropic, ProviderProfile.Google })
        {
            data.Add(provider.Name, "late");
        }

        return data;
    }

    public static TheoryData<string, string, int> LastingFailures()
    {
        TheoryData<string, string, int> data = [];

        foreach (var provider in ProviderProfile.All)
        {
            data.Add(provider.Name, "too-long", 400);
            data.Add(provider.Name, "rejected", 400);
            data.Add(provider.Name, "wrong-key", 401);
        }

        // A provider that asks for more patience than the host has is not asked again. Google asks in the body, which its provider does not read.
        foreach (var provider in ProviderProfile.All.Where(profile => profile != ProviderProfile.Google))
        {
            data.Add(provider.Name, "impatient", 429);
        }

        return data;
    }

    private static SimulatedAnswer failureOf(string name) =>
        name switch
        {
            "overloaded" => SimulatedAnswer.Failing(FailureKind.Status, 529),
            "rate-limited" => SimulatedAnswer.Failing(FailureKind.Status, 429),
            "server-error" => SimulatedAnswer.Failing(FailureKind.Status, 500),
            "unreadable" => SimulatedAnswer.Failing(FailureKind.Unreadable),
            "disconnect" => SimulatedAnswer.Failing(FailureKind.Disconnect),
            "late" => SimulatedAnswer.Of("too late") with { DelayMilliseconds = 60_000 },
            "too-long" => SimulatedAnswer.Failing(FailureKind.TooLong),
            "rejected" => SimulatedAnswer.Failing(FailureKind.Status, 400),
            "wrong-key" => SimulatedAnswer.Failing(FailureKind.Status, 401),
            _ => SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 3600),
        };

    private static HttpRequestMessage rawRequest(ProviderProfile profile, string text)
    {
        var (path, body) = profile.Name switch
        {
            "anthropic" => ("messages", $$"""{ "model": "m", "max_tokens": 16, "messages": [{ "role": "user", "content": "{{text}}" }] }"""),
            "google" => ("models/m:generateContent", $$"""{ "contents": [{ "parts": [{ "text": "{{text}}" }] }] }"""),
            _ => ("chat/completions", $$"""{ "model": "m", "messages": [{ "role": "user", "content": "{{text}}" }] }"""),
        };
        HttpRequestMessage message = new(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        message.Headers.Add("Authorization", $"Bearer {ProviderKey}");
        message.Headers.Add("x-api-key", ProviderKey);
        message.Headers.Add("anthropic-version", "2023-06-01");
        message.Headers.Add("x-goog-api-key", ProviderKey);

        return message;
    }

    /// <returns>The text that a stream delivered before its connection broke.</returns>
    private static async Task<string> readUntilItBreaksAsync(IAsyncEnumerable<LanguageModelChunk> stream)
    {
        StringBuilder text = new();
        var read = async () =>
        {
            await foreach (var chunk in stream)
            {
                text.Append(chunk.ContentDelta);
            }
        };

        // The connection ends in the middle of the body, or before the response started at all.
        (await read.Should().ThrowAsync<Exception>()).Which.Should().Match(exception => exception is IOException || exception is LanguageModelException);

        return text.ToString();
    }

    private Task<SimulatorHost> startAsync(params SimulatedAnswer[] script) => StartAsync(Options with { Replay = Recording.OfAnswers(script) });
}
