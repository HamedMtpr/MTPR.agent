using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Monitoring;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

public sealed class UsageEstimatorTests : UnitTest
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(4, 8, 1, 2)]
    [InlineData(5, 9, 2, 3)]
    [InlineData(4_000, 401, 1_000, 101)]
    public void Estimate_Should_CountOneTokenForEveryFourCharacters_RoundedUp(int promptCharacters, int completionCharacters, int promptTokens, int completionTokens)
    {
        var request = new LanguageModelRequest("m", [new(ChatRole.System, new string('s', promptCharacters / 2)), new(ChatRole.User, new string('u', promptCharacters - (promptCharacters / 2)))]);

        var actual = UsageEstimator.Estimate(request, completionCharacters);

        actual.Should().Be(new TokenUsage(promptTokens, completionTokens));
    }
}
