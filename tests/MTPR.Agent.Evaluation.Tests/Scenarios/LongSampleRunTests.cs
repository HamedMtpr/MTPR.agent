namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// The scenarios whose runs and checks take the longest: tests that have to notice a defect, and a task that is continued.
/// </summary>
[Trait("Category", "EndToEnd")]
[Trait("Category", "RealDotnet")]
public sealed class LongSampleRunTests : ScenarioReplayTest
{
    [Fact]
    public async Task GenerateTests_Should_NoticeCodeWithADefect_AndLeaveTheProductionCodeAlone()
    {
        var actual = await RunSampleAsync("generate-tests");

        actual.Checks.Select(check => check.Details).Should().StartWith(
        [
            "The agent completed the task.",
            "13 of 13 test(s) passed.",
            "4 of 13 test(s) fail on the changed code, so the tests notice it.",
            "1 of 13 test(s) fail on the changed code, so the tests notice it.",
            "Nothing differs from the commit from before the run.",
        ]);
    }

    [Fact]
    public async Task ContinuedTask_Should_BeCompletedByTheRunThatContinuesIt()
    {
        var actual = await RunSampleAsync("continued-task");

        actual.Continued.Should().BeTrue();
        actual.Usage.ModelCalls.Should().Be(11, "five calls of the run that the limit stopped, and six of the run that continued the task");
        actual.Checks[1].Details.Should().Be("20 of 20 test(s) passed.");
    }
}
