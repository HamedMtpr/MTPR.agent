using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// Base of the tests that run a scenario of the repository with recorded answers: one command, the provider simulator and no key.
/// The agent is assembled as a host assembles it, and the compiler, the test runner and Git are real. Only the answers of the model are a script.
/// </summary>
public abstract class ScenarioReplayTest : EvaluationTest
{
    /// <summary>
    /// Gets the directory of the scenarios of the repository.
    /// </summary>
    protected static string RepositoryScenarios { get; } = ScenarioCatalog.Locate(null, AppContext.BaseDirectory);

    /// <returns>The path of a recording that shows a defect.</returns>
    protected static string RegressionOf(string name) => Path.GetFullPath(Path.Combine(RepositoryScenarios, "..", "regressions", name + ".json"));

    /// <summary>
    /// Runs a scenario with its sample and expects that every check passes.
    /// </summary>
    /// <returns>The result of the run.</returns>
    private protected async Task<RunResult> RunSampleAsync(string scenario)
    {
        var result = await ReplayAsync(scenario, Path.GetFullPath(Path.Combine(RepositoryScenarios, "..", "samples")));

        result.Usage.UnreadableToolCalls.Should().Be(0);
        result.Usage.RejectedAnswers.Should().Be(0);

        return result;
    }

    /// <summary>
    /// Runs a scenario with the answers of a recording, or of the recording of the scenario in a directory, and expects that every check passes.
    /// </summary>
    /// <returns>The result of the run.</returns>
    private protected async Task<RunResult> ReplayAsync(string scenario, string recording)
    {
        var actual = await RunRecordingAsync(scenario, recording);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var result = ResultOf(scenario);

        result.Passed.Should().BeTrue(actual.Output);
        result.Status.Should().Be(AgentStatus.Succeeded);
        result.Checks.Should().OnlyContain(check => check.Passed);

        return result;
    }

    /// <summary>
    /// Runs a scenario of the repository with the answers of a recording, whatever the outcome of the run is.
    /// </summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="recording">The recording, or the directory of the recordings of the scenarios.</param>
    /// <param name="output">The directory of the runs; the one of the test when omitted.</param>
    /// <param name="options">Further options of the command.</param>
    /// <returns>What the command returned and wrote.</returns>
    protected async Task<CommandOutcome> RunRecordingAsync(string scenario, string recording, string? output = null, params string[] options)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);

        timeout.CancelAfter(TestTimeLimits.RealDotnet);

        // The command starts inside the repository and finds the scenarios by itself. The packages come from the cache that this build used.
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        var environment = EnvironmentOf(packages is null ? [] : [("NUGET_PACKAGES", packages)]) with { CurrentDirectory = AppContext.BaseDirectory };

        return await RunAsync(environment, timeout.Token, ["run", scenario, "--replay", recording, "--output", output ?? Runs, .. options]);
    }

    /// <returns>The requests that the agent sent in a run, with the answers that they got.</returns>
    protected IReadOnlyList<RecordedExchange> ExchangesOf(string run) =>
        Recording.Load(PathOf("runs", run, "recording.json")).Exchanges;
}
