namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// The scenarios that run as an engineering task with the workflow and the evidence of its kind.
/// </summary>
[Trait("Category", "EndToEnd")]
[Trait("Category", "RealDotnet")]
public sealed class EngineeringSampleRunTests : ScenarioReplayTest
{
    [Fact]
    public async Task FixBug_Should_PassTheTestsThatReproduceTheReport()
    {
        var actual = await RunSampleAsync("fix-bug");

        actual.Checks[1].Details.Should().Be("12 of 12 test(s) passed.");
        actual.Tools.Should().Contain(tool => tool.Tool == "run_tests" && tool.Calls == 2 && tool.Failed == 1, "the test that reproduces the bug failed before the fix");
    }

    [Fact]
    public async Task Refactor_Should_KeepTheBehavior_AndMoveTheRates()
    {
        var actual = await RunSampleAsync("refactor");

        actual.Checks.Select(check => check.Name).Should().Equal(
            "completion", "tests of the repository and of the scenario", "the invoice uses the new class", "audit log");
        actual.Tools.Should().Contain(tool => tool.Tool == "run_tests" && tool.Calls == 2, "the tests ran before the first change and after the last one");
    }

    [Fact]
    public async Task ChangeSeveralFiles_Should_PassTheTestsOfEveryChange()
    {
        var actual = await RunSampleAsync("change-several-files");

        actual.Checks[1].Details.Should().Be("11 of 11 test(s) passed.");
        actual.Tools.Should().Contain(tool => tool.Tool == "edit_file" && tool.Calls == 3);
    }
}
