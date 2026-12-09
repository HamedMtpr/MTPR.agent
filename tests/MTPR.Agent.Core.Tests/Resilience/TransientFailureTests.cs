using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Resilience;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Resilience;

public sealed class TransientFailureTests : UnitTest
{
    [Theory]
    [InlineData(408, true)]
    [InlineData(425, true)]
    [InlineData(429, true)]
    [InlineData(500, true)]
    [InlineData(502, true)]
    [InlineData(503, true)]
    [InlineData(504, true)]
    [InlineData(529, true)]
    [InlineData(400, false)]
    [InlineData(401, false)]
    [InlineData(403, false)]
    [InlineData(404, false)]
    [InlineData(422, false)]
    [InlineData(501, false)]
    public void IsTransient_Should_GoByTheStatusOfAResponse(int statusCode, bool expected)
    {
        TransientFailure.IsTransient(new LanguageModelException("failed", statusCode)).Should().Be(expected);
    }

    [Fact]
    public void IsTransient_Should_BeTrue_ForACallThatGotNoUsableResponse()
    {
        TransientFailure.IsTransient(new LanguageModelException("The request could not be sent.")).Should().BeTrue();
        TransientFailure.IsTransient(new TaskCanceledException("The request timed out.")).Should().BeTrue();
        TransientFailure.IsTransient(new HttpRequestException("The connection was reset.")).Should().BeTrue();
        TransientFailure.IsTransient(new IOException("The response ended too early.")).Should().BeTrue();
        TransientFailure.IsTransient(new JsonException("The response is not JSON.")).Should().BeTrue();
    }

    [Fact]
    public void IsTransient_Should_BeFalse_ForAFailureThatWillHappenAgain()
    {
        TransientFailure.IsTransient(new InvalidOperationException("The model is not configured.")).Should().BeFalse();
        TransientFailure.IsTransient(new ArgumentException("The request is not valid.")).Should().BeFalse();
    }
}
