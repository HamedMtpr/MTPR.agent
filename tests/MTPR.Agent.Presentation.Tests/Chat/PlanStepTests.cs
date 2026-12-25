using System.Text.Json;
using MTPR.Agent.Presentation.Chat;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class PlanStepTests : UnitTest
{
    [Fact]
    public void ReadAll_Should_ReadTheStepsOfAPlan()
    {
        const string plan = """
            {"steps":[{"description":"Read","status":"done"},{"description":"Write","status":"in_progress"},{"description":"Test","status":"pending"}]}
            """;

        read(plan).Should().Equal(new PlanStep("Read", IsDone: true, IsInProgress: false), new("Write", false, true), new("Test", false, false));
    }

    [Theory]
    [InlineData("\"steps\"")]
    [InlineData("{}")]
    [InlineData("""{"steps":"Read, then write"}""")]
    [InlineData("""{"steps":["Read"]}""")]
    public void ReadAll_Should_FindNoSteps_WhenTheModelWroteThemInAnotherForm(string arguments) => read(arguments).Should().BeEmpty();

    [Fact]
    public void ReadAll_Should_LeaveOutWhatAStepDoesNotSay() =>
        read("""{"steps":[{"status":"done"},{"description":3}]}""").Should().Equal(new PlanStep("", true, false), new("", false, false));

    private static IReadOnlyList<PlanStep> read(string arguments) => PlanStep.ReadAll(JsonSerializer.Deserialize<JsonElement>(arguments));
}
