using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// A run that M14 recorded with a live model replays through the agent service with the same outcome as in a session of this process.
/// The runner drives the service through the protocol as a client does: it starts the run, follows its events and answers its requests for approval.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class ServiceReplayTests : ScenarioReplayTest
{
    [Fact]
    public async Task RecordedRunOfTheValidation_Should_ReplayThroughTheAgentService_WithTheOutcomeThatItHasWithoutIt()
    {
        var recording = Path.GetFullPath(Path.Combine(RepositoryScenarios, "..", "validation", "blind-1", "recordings", "answer-question.json"));

        var direct = await RunRecordingAsync("answer-question", recording, PathOf("direct"));
        var serviced = await RunRecordingAsync("answer-question", recording, Runs, "--through-service");

        serviced.Code.Should().Be(direct.Code, serviced.Output + serviced.Error);
        serviced.Output.Should().Contain("through the agent service");

        var expected = RunResult.Load(PathOf("direct", "answer-question", RunResult.FileName));
        var actual = ResultOf("answer-question");

        // The reference of the replays expects this run to pass after 3 iterations and 3 model calls.
        actual.Should().BeEquivalentTo(new { Passed = true, Status = expected.Status, Continued = false });
        actual.Status.Should().Be(expected.Status);
        actual.Usage.Iterations.Should().Be(3).And.Be(expected.Usage.Iterations);
        actual.Usage.ModelCalls.Should().Be(3).And.Be(expected.Usage.ModelCalls);
        actual.Tools.Should().Equal(expected.Tools);
        actual.Checks.Select(check => (check.Name, check.Passed)).Should().Equal(expected.Checks.Select(check => (check.Name, check.Passed)));
    }
}
