using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Tests.Scenarios;

namespace MTPR.Agent.Evaluation.Tests.Regressions;

/// <summary>
/// The defects that a run with a real model showed on the way from a change to its completion. Their recordings build, test and review,
/// so the compiler and the test runner are real.
/// </summary>
[Trait("Category", "EndToEnd")]
[Trait("Category", "RealDotnet")]
public sealed class WorkflowRegressionTests : ScenarioReplayTest
{
    [Fact]
    public async Task Workflow_Should_NameTheTargetThatCompletionCanVerify()
    {
        // A run with a real model showed it: the workflow did not say which target a change of source code needs. The model built and tested
        // the solution, and learned from the completion check that it had to build, test and review once more with a project.
        // The recording holds the answers of such a run.
        var actual = await ReplayAsync("add-feature", RegressionOf("solution-target"));

        ExchangesOf("add-feature")[0].Added[0].Text.Should()
            .Contain("Give both the same target.")
            .And.Contain("After a change of source code the target is a project and not a solution: the test project that references the changed code.");

        // The completion check still refuses a solution, which is the detour of the recording.
        actual.Tools.Should().Contain(new ToolCount("complete_task", 2, 1, 0));
        actual.Tools.Should().Contain(new ToolCount("review_code", 2, 0, 0));
    }
}
