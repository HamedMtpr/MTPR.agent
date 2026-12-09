using System.Net;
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

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
