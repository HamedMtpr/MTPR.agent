using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models;

public sealed class LanguageModelChunkTests : UnitTest
{
    [Fact]
    public void Constructor_Should_LeaveFinishReasonEmpty_When_NotProvided()
    {
        var actual = new LanguageModelChunk("hello");

        actual.ContentDelta.Should().Be("hello");
        actual.FinishReason.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_ExposeFinishReason_When_Provided()
    {
        var actual = new LanguageModelChunk("", FinishReason.Stop);

        actual.FinishReason.Should().Be(FinishReason.Stop);
    }
}
