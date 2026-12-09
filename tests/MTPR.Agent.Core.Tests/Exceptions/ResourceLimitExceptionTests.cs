using MTPR.Agent.Core.Exceptions;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Exceptions;

public sealed class ResourceLimitExceptionTests : UnitTest
{
    [Fact]
    public void Constructor_Should_KeepTheLimitAndTheMessage()
    {
        var actual = new ResourceLimitException("tokens", "The run reached its limit of 100 tokens: it used 110.");

        actual.Limit.Should().Be("tokens");
        actual.Message.Should().Be("The run reached its limit of 100 tokens: it used 110.");
    }
}
