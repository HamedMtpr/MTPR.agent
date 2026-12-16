using System.Net;
using System.Text;
using MTPR.Agent.Evaluation.Tests.TestDoubles;
using MTPR.Agent.Evaluation.Verification;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Verification;

public sealed class ProviderProbeTests : UnitTest, IDisposable
{
    private const string address = "https://api.gapgpt.example/v1/";
    private const string refusal = """{"error":{"message":"Incorrect API key provided.","type":"invalid_request_error"}}""";
    private const string completion = """{"choices":[{"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":14,"completion_tokens":1}}""";

    private readonly StringWriter output = new();

    private static CancellationToken token => TestContext.Current.CancellationToken;

    public void Dispose() => output.Dispose();

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Probe_Should_ConfirmTheService_WhenItRefusesARequestWithoutAKey(HttpStatusCode status)
    {
        StubHttpHandler service = new((_, _) => Task.FromResult(json(status, refusal)));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeTrue();
        outputLines().Should().Equal(
            $"Provider 'gapgpt' at {address}",
            $"Request without a key: POST {address}chat/completions",
            $"  Status {(int)status}, application/json: {refusal}",
            "The service answers as the provider expects.");

        // The provider sent the request as it sends every request, with a key that is empty.
        service.Requests.Should().Equal(($"{address}chat/completions", "Bearer"));
    }

    [Fact]
    public async Task Probe_Should_NotConfirmAnAddress_ThatDoesNotKnowTheCall()
    {
        StubHttpHandler service = new((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent("Not Found"u8.ToArray()) }));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeFalse();
        outputLines().Skip(2).Should().Equal(
            "  Status 404, content without a type: Not Found",
            "The service does not answer as the provider expects.");
    }

    [Fact]
    public async Task Probe_Should_ShowTheWaitThatABusyServiceAsksFor()
    {
        StubHttpHandler service = new((_, _) =>
        {
            var busy = json(HttpStatusCode.TooManyRequests, """{"error":{"message":"Rate limit reached."}}""");

            busy.Headers.RetryAfter = new(TimeSpan.FromSeconds(7));

            return Task.FromResult(busy);
        });

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeFalse();
        outputLines()[2].Should().Be("""  Status 429, asks to wait 7 s, application/json: {"error":{"message":"Rate limit reached."}}""");
    }

    [Fact]
    public async Task Probe_Should_AcceptAServiceThatNeedsNoKey()
    {
        // A local server answers a request without a key, and it reports no usage here.
        StubHttpHandler service = new((_, _) => Task.FromResult(json(HttpStatusCode.OK, """{"choices":[{"message":{"content":"ok"},"finish_reason":"length"}]}""")));

        var actual = await new ProviderProbe("local", new("http://localhost:11434/v1/"), TimeSpan.FromSeconds(30), output, () => service).RunAsync("llama3", key: null, token);

        actual.Should().BeTrue();
        outputLines()[1].Should().Be("Request without a key: POST http://localhost:11434/v1/chat/completions");
        outputLines()[2].Should().MatchRegex(@"^  Answer after \d+\.\d s: 'ok', finish reason Length, no usage reported\.$");
        service.Requests.Should().ContainSingle().Which.Authorization.Should().BeNull("the provider of a local server sends no key when it has none");
    }

    [Fact]
    public async Task Probe_Should_SendASecondRequestWithTheKey_AndShowTheAnswerAndTheUsage()
    {
        StubHttpHandler service = new((request, _) => Task.FromResult(request.Headers.Authorization!.Parameter is null
            ? json(HttpStatusCode.Unauthorized, refusal)
            : json(HttpStatusCode.OK, completion)));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", "sk-live-0123456789", token);

        actual.Should().BeTrue();
        outputLines().Should().HaveCount(6);
        outputLines()[3].Should().Be($"Request with the key: POST {address}chat/completions");
        outputLines()[4].Should().MatchRegex(@"^  Answer after \d+\.\d s: 'ok', finish reason Stop, 14 \+ 1 tokens\.$");
        outputLines()[5].Should().Be("The service answers as the provider expects.");
        service.Requests.Select(request => request.Authorization).Should().Equal("Bearer", "Bearer sk-live-0123456789");

        // The key is sent to the service and written nowhere.
        output.ToString().Should().NotContain("sk-live");
    }

    [Fact]
    public async Task Probe_Should_NotConfirmAService_ThatRefusesTheKey()
    {
        StubHttpHandler service = new((_, _) => Task.FromResult(json(HttpStatusCode.Unauthorized, refusal)));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", "sk-live-0123456789", token);

        actual.Should().BeFalse();
        outputLines()[4].Should().Be($"  Status 401, application/json: {refusal}");
        outputLines()[5].Should().Be("The service does not answer as the provider expects.");
    }

    [Fact]
    public async Task Probe_Should_SayThatTheServiceWasNotReached()
    {
        StubHttpHandler service = new((_, _) => throw new HttpRequestException("No such host is known."));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeFalse();
        outputLines()[2].Should().Be("  No usable answer: GapGPT request could not be sent. No such host is known.");
    }

    [Fact]
    public async Task Probe_Should_SayThatAnAnswerHasNoText()
    {
        StubHttpHandler service = new((_, _) => Task.FromResult(json(HttpStatusCode.OK, "{}")));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeFalse();
        outputLines()[2].Should().Be("  No usable answer: GapGPT response contains no choices.");
    }

    [Fact]
    public async Task Probe_Should_SayThatAnAnswerIsNotAnAnswerOfTheProvider()
    {
        // The address of a web site answers with a page.
        StubHttpHandler service = new((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html><body>Welcome</body></html>", Encoding.UTF8, "text/html") }));

        var actual = await probeOf(service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeFalse();
        outputLines()[2].Should().StartWith("  The answer cannot be read as an answer of the provider: ").And.EndWith(" It is text/html: <html><body>Welcome</body></html>");
    }

    [Fact]
    public async Task Probe_Should_SayThatTheServiceDidNotAnswerInTime()
    {
        StubHttpHandler service = new(async (_, cancellation) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellation);

            return json(HttpStatusCode.OK, completion);
        });

        var actual = await new ProviderProbe("gapgpt", new(address), TimeSpan.FromMilliseconds(100), output, () => service).RunAsync("gpt-4o-mini", key: null, token);

        actual.Should().BeFalse();
        outputLines()[1].Should().Be($"Request without a key: POST {address}chat/completions");
        outputLines()[2].Should().Be("  No answer within 0.1 second(s).");
    }

    [Fact]
    public async Task Probe_Should_Stop_WhenItIsCancelled()
    {
        using CancellationTokenSource stopped = new();
        StubHttpHandler service = new(async (_, cancellation) =>
        {
            await stopped.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellation);

            return json(HttpStatusCode.OK, completion);
        });

        var probe = () => probeOf(service).RunAsync("gpt-4o-mini", key: null, stopped.Token);

        await probe.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Probe_Should_RefuseAProviderThatItDoesNotKnow()
    {
        var probe = () => new ProviderProbe("mistral", new(address), TimeSpan.FromSeconds(1), output).RunAsync("m", key: null, token);

        (await probe.Should().ThrowAsync<EvaluationException>()).WithMessage("The provider 'mistral' is not known.*");
    }

    private ProviderProbe probeOf(StubHttpHandler service) => new("gapgpt", new(address), TimeSpan.FromSeconds(30), output, () => service);

    private string[] outputLines() => output.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static HttpResponseMessage json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
