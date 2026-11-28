using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models;

public sealed class LanguageModelRequestTests : UnitTest
{
    [Fact]
    public void Constructor_Should_LeaveOptionalValuesEmpty_When_NotProvided()
    {
        var messages = new[] { new ChatMessage(ChatRole.User, "hi") };

        var actual = new LanguageModelRequest("model-1", messages);

        actual.Model.Should().Be("model-1");
        actual.Messages.Should().BeEquivalentTo(messages);
        actual.Temperature.Should().BeNull();
        actual.MaxOutputTokens.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_ExposeOptionalValues_When_Provided()
    {
        var actual = new LanguageModelRequest(
            "model-1",
            [],
            Temperature: 0.5,
            MaxOutputTokens: 100);

        actual.Temperature.Should().Be(0.5);
        actual.MaxOutputTokens.Should().Be(100);
    }
}
