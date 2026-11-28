using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models;

public sealed class LanguageModelResponseTests : UnitTest
{
    [Fact]
    public void Constructor_Should_ExposeAllValues()
    {
        var usage = new TokenUsage(3, 4);

        var actual = new LanguageModelResponse("answer", FinishReason.Length, usage);

        actual.Content.Should().Be("answer");
        actual.FinishReason.Should().Be(FinishReason.Length);
        actual.Usage.Should().Be(usage);
    }

    [Fact]
    public void Constructor_Should_AllowMissingUsage()
    {
        var actual = new LanguageModelResponse("answer", FinishReason.Stop, null);

        actual.Usage.Should().BeNull();
    }
}
