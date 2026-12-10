using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Scenarios;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// Base of the tests that run a scenario of the repository with its sample: one command, the provider simulator and no key.
/// The agent is assembled as a host assembles it, and the compiler, the test runner and Git are real. Only the answers of the model are a script.
/// </summary>
public abstract class SampleRunTest : EvaluationTest
{
    private static readonly string scenarios = ScenarioCatalog.Locate(null, AppContext.BaseDirectory);

    /// <summary>
    /// Runs a scenario with its sample and expects that every check passes.
    /// </summary>
    /// <returns>The result of the run.</returns>
    private protected async Task<RunResult> RunSampleAsync(string scenario)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);

        timeout.CancelAfter(TestTimeLimits.RealDotnet);

        // The command starts inside the repository and finds the scenarios by itself. The packages come from the cache that this build used.
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        var environment = EnvironmentOf(packages is null ? [] : [("NUGET_PACKAGES", packages)]) with { CurrentDirectory = AppContext.BaseDirectory };
        var samples = Path.GetFullPath(Path.Combine(scenarios, "..", "samples"));

        var actual = await RunAsync(environment, timeout.Token, "run", scenario, "--replay", samples, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var result = ResultOf(scenario);

        result.Passed.Should().BeTrue(actual.Output);
        result.Status.Should().Be(AgentStatus.Succeeded);
        result.Checks.Should().OnlyContain(check => check.Passed);
        result.Usage.UnreadableToolCalls.Should().Be(0);
        result.Usage.RejectedAnswers.Should().Be(0);

        return result;
    }
}
