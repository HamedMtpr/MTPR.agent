using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Exceptions;

public sealed class LanguageModelExceptionTests : UnitTest
{
    [Fact]
    public void Constructor_Should_LeaveStatusCodeEmpty_When_OnlyMessageIsGiven()
    {
        var actual = new LanguageModelException("Failed");

        actual.Message.Should().Be("Failed");
        actual.StatusCode.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_KeepInnerException()
    {
        var inner = new InvalidOperationException();

        var actual = new LanguageModelException("Failed", inner);

        actual.InnerException.Should().BeSameAs(inner);
    }

    [Fact]
    public void Constructor_Should_ExposeStatusCode()
    {
        var actual = new LanguageModelException("Failed", 429);

        actual.StatusCode.Should().Be(429);
        actual.RetryAfter.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_ExposeTheWaitThatTheProviderAsksFor()
    {
        var actual = new LanguageModelException("Failed", 429, TimeSpan.FromSeconds(20));

        actual.StatusCode.Should().Be(429);
        actual.RetryAfter.Should().Be(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void FromResponse_Should_NameTheProviderAndTheStatus()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.InternalServerError);

        var actual = LanguageModelException.FromResponse("GapGPT", response);

        actual.Message.Should().Be("GapGPT request failed with status 500.");
        actual.StatusCode.Should().Be(500);
        actual.RetryAfter.Should().BeNull();
    }

    [Fact]
    public void FromResponse_Should_ReadTheWaitInSeconds()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new(TimeSpan.FromSeconds(17));

        var actual = LanguageModelException.FromResponse("GapGPT", response);

        actual.StatusCode.Should().Be(429);
        actual.RetryAfter.Should().Be(TimeSpan.FromSeconds(17));
    }

    [Fact]
    public void FromResponse_Should_ReadTheWaitUntilADate()
    {
        var now = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
        using var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter = new(now.AddSeconds(45));

        var actual = LanguageModelException.FromResponse("GapGPT", response, new FixedClock(now));

        actual.RetryAfter.Should().Be(TimeSpan.FromSeconds(45));
    }

    [Fact]
    public void FromResponse_Should_AskForNoWait_When_TheDateHasPassed_OrTheWaitIsZero()
    {
        var now = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
        using var past = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        using var zero = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        past.Headers.RetryAfter = new(now.AddSeconds(-5));
        zero.Headers.RetryAfter = new(TimeSpan.Zero);

        LanguageModelException.FromResponse("GapGPT", past, new FixedClock(now)).RetryAfter.Should().BeNull();
        LanguageModelException.FromResponse("GapGPT", zero).RetryAfter.Should().BeNull();
    }

    [Fact]
    public void FromResponse_Should_Throw_When_TheResponseIsMissing()
    {
        var act = () => LanguageModelException.FromResponse("GapGPT", null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("""{ "error": { "code": "invalid_api_key", "message": "This API key does not exist or was deleted.", "type": "authentication_error" } }""", "This API key does not exist or was deleted.")]
    [InlineData("""{ "type": "error", "error": { "type": "overloaded_error", "message": "Overloaded" } }""", "Overloaded")]
    [InlineData("""{ "error": "model 'llama9' not found" }""", "model 'llama9' not found")]
    [InlineData("""{ "error": { "message": "The request\r\n  has two lines." } }""", "The request has two lines.")]
    public async Task FromResponseAsync_Should_AddWhatTheServiceSaysAboutTheFailure(string body, string expected)
    {
        using var response = responseOf(HttpStatusCode.Unauthorized, body);

        var actual = await LanguageModelException.FromResponseAsync("GapGPT", response, token);

        actual.Message.Should().Be($"GapGPT request failed with status 401: {expected}");
        actual.StatusCode.Should().Be(401);
        actual.RetryAfter.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html><body>502 Bad Gateway</body></html>")]
    [InlineData("""[ { "error": { "message": "A list is not a description." } } ]""")]
    [InlineData("""{ "message": "No error object." }""")]
    [InlineData("""{ "error": { "type": "server_error" } }""")]
    [InlineData("""{ "error": { "message": 500 } }""")]
    [InlineData("""{ "error": { "message": "  " } }""")]
    [InlineData("""{ "error": null }""")]
    public async Task FromResponseAsync_Should_NameTheStatusAlone_When_TheServiceSaysNothingThatCanBeRead(string body)
    {
        using var response = responseOf(HttpStatusCode.BadGateway, body);

        var actual = await LanguageModelException.FromResponseAsync("GapGPT", response, token);

        actual.Message.Should().Be("GapGPT request failed with status 502.");
        actual.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task FromResponseAsync_Should_CutALongMessageOff()
    {
        using var response = responseOf(HttpStatusCode.BadRequest, $$"""{ "error": { "message": "{{new string('x', 600)}}" } }""");

        var actual = await LanguageModelException.FromResponseAsync("GapGPT", response, token);

        actual.Message.Should().Be($"GapGPT request failed with status 400: {new string('x', 500)} [...]");
    }

    [Fact]
    public async Task FromResponseAsync_Should_NameTheStatusAlone_When_TheBodyBreaksOff()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new BrokenContent() };
        response.Headers.RetryAfter = new(TimeSpan.FromSeconds(3));

        var actual = await LanguageModelException.FromResponseAsync("GapGPT", response, token);

        actual.Message.Should().Be("GapGPT request failed with status 503.");
        actual.RetryAfter.Should().Be(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task FromResponseAsync_Should_ReadTheWaitFromTheHeader_BeforeItAsksForTheWaitInTheBody()
    {
        using var response = responseOf(HttpStatusCode.TooManyRequests, """{ "error": { "message": "Busy.", "wait": 40 } }""");
        response.Headers.RetryAfter = new(TimeSpan.FromSeconds(17));

        var actual = await LanguageModelException.FromResponseAsync("Google", response, token, waitInBody);

        actual.Message.Should().Be("Google request failed with status 429: Busy.");
        actual.RetryAfter.Should().Be(TimeSpan.FromSeconds(17));
    }

    [Fact]
    public async Task FromResponseAsync_Should_ReadTheWaitFromTheBody_ForAServiceThatNamesItThere()
    {
        var now = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
        using var named = responseOf(HttpStatusCode.TooManyRequests, """{ "error": { "message": "Busy.", "wait": 40 } }""");
        using var unnamed = responseOf(HttpStatusCode.TooManyRequests, """{ "error": { "message": "Busy." } }""");
        using var negative = responseOf(HttpStatusCode.TooManyRequests, """{ "error": { "wait": -5 } }""");
        using var page = responseOf(HttpStatusCode.TooManyRequests, "Too many requests");

        (await LanguageModelException.FromResponseAsync("Google", named, token, waitInBody, new FixedClock(now))).RetryAfter.Should().Be(TimeSpan.FromSeconds(40));
        (await LanguageModelException.FromResponseAsync("Google", unnamed, token, waitInBody)).RetryAfter.Should().BeNull();
        (await LanguageModelException.FromResponseAsync("Google", negative, token, waitInBody)).RetryAfter.Should().BeNull();
        (await LanguageModelException.FromResponseAsync("Google", page, token, waitInBody)).RetryAfter.Should().BeNull("a body that is no object is not handed to the reader");
    }

    [Fact]
    public async Task FromResponseAsync_Should_Throw_When_TheResponseIsMissing()
    {
        var act = () => LanguageModelException.FromResponseAsync("GapGPT", null!, token);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private static CancellationToken token => TestContext.Current.CancellationToken;

    // A service of the tests names its wait as a number of seconds in its error object.
    private static TimeSpan? waitInBody(JsonElement body) =>
        body.GetProperty("error").TryGetProperty("wait", out var seconds) ? TimeSpan.FromSeconds(seconds.GetInt32()) : null;

    private static HttpResponseMessage responseOf(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>
    /// The body of a response whose connection breaks while it is read.
    /// </summary>
    private sealed class BrokenContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new IOException("The connection was closed.");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;

            return false;
        }
    }
}
