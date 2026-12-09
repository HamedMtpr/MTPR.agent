using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Models;

public sealed class SimulatedAnswerTests : UnitTest
{
    [Fact]
    public void Of_Should_CreateAnAnswerThatSucceeds()
    {
        var actual = SimulatedAnswer.Of("Done.", AnswerFinish.Length);

        actual.Should().Be(new SimulatedAnswer { Text = "Done.", Finish = AnswerFinish.Length });
        SimulatedAnswer.Of("Done.").Finish.Should().Be(AnswerFinish.Stop);
        actual.Problem().Should().BeNull();
    }

    [Fact]
    public void Failing_Should_CreateAnAnswerThatFails()
    {
        var actual = SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 3);

        actual.Text.Should().BeNull();
        actual.Failure.Should().Be(new SimulatedFailure { Kind = FailureKind.Status, Status = 429, RetryAfterSeconds = 3 });
        actual.Problem().Should().BeNull();
        SimulatedAnswer.Failing(FailureKind.Disconnect).Failure.Should().Be(new SimulatedFailure { Kind = FailureKind.Disconnect });
    }

    [Fact]
    public void Json_Should_LeaveOutWhatIsNotSet_AndAlwaysNameTheKindOfAFailure()
    {
        var text = JsonSerializer.Serialize(SimulatedAnswer.Of("a\nb"), SimulatorJson.Compact);
        var late = JsonSerializer.Serialize(SimulatedAnswer.Of("a", AnswerFinish.Filter) with { DelayMilliseconds = 20 }, SimulatorJson.Compact);
        var status = JsonSerializer.Serialize(SimulatedAnswer.Failing(FailureKind.Status, 503), SimulatorJson.Compact);
        var tooLong = JsonSerializer.Serialize(SimulatedAnswer.Failing(FailureKind.TooLong), SimulatorJson.Compact);

        text.Should().Be("""{"text":["a","b"]}""");
        late.Should().Be("""{"text":["a"],"finish":"filter","delayMilliseconds":20}""");
        status.Should().Be("""{"failure":{"kind":"status","status":503}}""");
        tooLong.Should().Be("""{"failure":{"kind":"too-long"}}""");
        JsonSerializer.Deserialize<SimulatedAnswer>(tooLong, SimulatorJson.Compact).Should().Be(SimulatedAnswer.Failing(FailureKind.TooLong));
    }

    [Theory]
    [InlineData("""{"failure":{"kind":"sometimes"}}""")]
    [InlineData("""{"failure":{"kind":1}}""")]
    [InlineData("""{"finish":"never"}""")]
    public void Json_Should_RejectANameThatIsNotAValue(string json)
    {
        var actual = () => JsonSerializer.Deserialize<SimulatedAnswer>(json, SimulatorJson.Compact);

        actual.Should().Throw<JsonException>();
    }

    [Fact]
    public void Problem_Should_AskForATextOrAFailure()
    {
        new SimulatedAnswer().Problem().Should().Be("An answer needs a text or a failure.");
        new SimulatedAnswer { Text = string.Empty }.Problem().Should().BeNull();
        SimulatedAnswer.Failing(FailureKind.Unreadable).Problem().Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(399)]
    [InlineData(600)]
    public void Problem_Should_AskForAStatusThatReportsAFailure(int? status)
    {
        var actual = SimulatedAnswer.Failing(FailureKind.Status, status).Problem();

        actual.Should().Be("A failure with a status needs a status from 400 to 599.");
    }

    [Theory]
    [InlineData(400)]
    [InlineData(599)]
    public void Problem_Should_AcceptTheStatusesOfFailures(int status)
    {
        SimulatedAnswer.Failing(FailureKind.Status, status).Problem().Should().BeNull();
    }

    [Fact]
    public void Problem_Should_RejectANegativeNumber()
    {
        const string expected = "A wait and a number of chunks cannot be negative.";

        (SimulatedAnswer.Of("x") with { DelayMilliseconds = -1 }).Problem().Should().Be(expected);
        SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: -1).Problem().Should().Be(expected);
        new SimulatedAnswer { Failure = new() { Kind = FailureKind.Disconnect, AfterChunks = -1 } }.Problem().Should().Be(expected);
        new SimulatedAnswer { Failure = new() { Kind = FailureKind.Disconnect, AfterChunks = 0, RetryAfterSeconds = 0 } }.Problem().Should().BeNull();
    }
}
