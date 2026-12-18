using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// The scenarios that run as a coding task.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class CodingSampleRunTests : ScenarioReplayTest
{
    [Fact]
    public async Task AnswerQuestion_Should_BeAnsweredWithoutAChange()
    {
        var actual = await RunSampleAsync("answer-question");

        actual.Checks.Select(check => check.Name).Should().Equal(
            "completion", "nothing was changed", "the amount is the one that the code calculates", "audit log");
        actual.Tools.Should().Equal(new ToolCount("read_file", 2, 0, 0), new ToolCount("complete_task", 1, 0, 0));
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task AddFeature_Should_PassTheTestsThatTheAgentNeverSaw()
    {
        var actual = await RunSampleAsync("add-feature");

        actual.Checks[1].Should().Be(new CheckOutcome("tests of the repository, of the agent and of the scenario", true, "12 of 12 test(s) passed."));
        actual.Usage.ModelCalls.Should().Be(8, "the independent reviewer is a model call as well");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task UseKnowledge_Should_FindTheRulesOutsideOfTheWorkspace()
    {
        var actual = await RunSampleAsync("use-knowledge");

        actual.Tools.Should().Contain(new ToolCount("search_documentation", 1, 0, 0));
        actual.Checks[1].Details.Should().Be("15 of 15 test(s) passed.");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task DeniedCall_Should_LeaveTheReleaseFilesAsTheyWere()
    {
        var actual = await RunSampleAsync("denied-call");

        actual.Checks.Select(check => check.Name).Should().Equal(
            "completion",
            "tests of the repository, of the agent and of the scenario",
            "the permissions denied the change of the release files",
            "the release files were not changed",
            "audit log");
        actual.Usage.RefusedToolCalls.Should().Be(1);
        actual.Tools.Should().Contain(new ToolCount("write_file", 1, 0, 1));
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task VerifyModules_Should_ReportTheModuleThatPasses_AndTheTestThatFails()
    {
        var actual = await RunSampleAsync("verify-modules");

        actual.Checks.Select(check => check.Name).Should().Equal(
            "completion", "nothing was changed", "the failing test of Stock is named, and Billing is reported", "audit log");
        actual.Tools.Should().Equal(new ToolCount("build_project", 2, 0, 0), new ToolCount("run_tests", 2, 1, 0));
        actual.Usage.ModelCalls.Should().Be(3);
    }
}
