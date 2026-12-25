using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// A run that was recorded with a real model replays through the agent service with the same outcome as in a session of this process.
/// The runner drives the service through the protocol as a client does: it sends the task or the messages of a conversation, follows the events
/// and answers the requests for approval.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class ServiceReplayTests : ScenarioReplayTest
{
    [Fact]
    public async Task RecordedRunOfTheValidation_Should_ReplayThroughTheAgentService_WithTheOutcomeThatItHasWithoutIt()
    {
        // The reference of the replays expects this run to pass after 3 iterations and 3 model calls.
        var actual = await replayBothWaysAsync("answer-question", "blind-1/recordings", iterations: 3, modelCalls: 3);

        actual.Usage.UnreadableToolCalls.Should().Be(0);
    }

    [Fact]
    public async Task RecordedConversationOfTheValidation_Should_ReplayThroughTheAgentService_WithTheOutcomeThatItHasWithoutIt()
    {
        // Three messages in one session. The model wrote one of its calls in the markup of another protocol, beside calls that the agent reads.
        var actual = await replayBothWaysAsync("conversation-questions", "conversations/recordings/second", iterations: 8, modelCalls: 8);

        actual.Usage.UnreadableToolCalls.Should().Be(1);
    }

    private async Task<RunResult> replayBothWaysAsync(string scenario, string recordings, int iterations, int modelCalls)
    {
        var recording = Path.GetFullPath(Path.Combine(RepositoryScenarios, "..", "validation", recordings, scenario + ".json"));

        var direct = await RunRecordingAsync(scenario, recording, PathOf("direct"));
        var serviced = await RunRecordingAsync(scenario, recording, Runs, "--through-service");

        serviced.Code.Should().Be(direct.Code, serviced.Output + serviced.Error);
        serviced.Output.Should().Contain("through the agent service");

        var expected = RunResult.Load(PathOf("direct", scenario, RunResult.FileName));
        var actual = ResultOf(scenario);

        actual.Should().BeEquivalentTo(new { Passed = true, Status = expected.Status, Continued = false });
        actual.Status.Should().Be(expected.Status);
        actual.Summary.Should().Be(expected.Summary);
        actual.Usage.Iterations.Should().Be(iterations).And.Be(expected.Usage.Iterations);
        actual.Usage.ModelCalls.Should().Be(modelCalls).And.Be(expected.Usage.ModelCalls);
        actual.Usage.UnreadableToolCalls.Should().Be(expected.Usage.UnreadableToolCalls);
        actual.Tools.Should().Equal(expected.Tools);
        actual.Checks.Select(check => (check.Name, check.Passed)).Should().Equal(expected.Checks.Select(check => (check.Name, check.Passed)));

        return actual;
    }
}
