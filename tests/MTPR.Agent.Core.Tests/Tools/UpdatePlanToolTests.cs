using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class UpdatePlanToolTests : WorkspaceTestBase
{
    private readonly CodingSession session = new();

    [Fact]
    public async Task ExecuteAsync_Should_StoreSteps_And_MapStatuses()
    {
        var call = CreateCall(
            "update_plan",
            """
            {
              "steps": [
                { "description": "a", "status": "done" },
                { "description": "b", "status": "in_progress" },
                { "description": "c", "status": "pending" }
              ]
            }
            """);

        var actual = await new UpdatePlanTool(session).ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("[Done] a").And.Contain("[InProgress] b").And.Contain("[Pending] c");
        session.Plan.Select(step => step.Status)
            .Should()
            .Equal(PlanStepStatus.Done, PlanStepStatus.InProgress, PlanStepStatus.Pending);
    }
}
