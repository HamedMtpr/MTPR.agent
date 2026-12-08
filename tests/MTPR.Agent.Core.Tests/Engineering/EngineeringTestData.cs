using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// Builds the state of engineering tasks for tests.
/// </summary>
public static class EngineeringTestData
{
    public static readonly DateTimeOffset Started = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    public static TaskCheckpoint Checkpoint(
        string id = "task-1",
        EngineeringTaskKind kind = EngineeringTaskKind.BugFix,
        AgentStatus? status = AgentStatus.IterationLimitReached,
        DateTimeOffset? updatedAt = null) =>
        new(
            id,
            "Orders with a discount get the wrong total.",
            kind,
            "Shop.slnx",
            status,
            status is null ? string.Empty : "Stopped after 25 iterations without completing the task.",
            Runs: 1,
            Iterations: 25,
            Started,
            updatedAt ?? Started.AddMinutes(30),
            [new("Reproduce the bug", PlanStepStatus.Done), new("Fix the cause", PlanStepStatus.InProgress)],
            "The discount is applied twice in OrderCalculator.Total.",
            ["tests/Shop.Tests/OrderTests.cs", "src/Shop/OrderCalculator.cs"],
            "0123456789abcdef0123456789abcdef01234567",
            [
                new TestRunRecord(0, "Shop.slnx", string.Empty, true, 12, []),
                new TestRunRecord(1, "Shop.slnx", "FullyQualifiedName~Discount", false, 1, ["Shop.Tests.OrderTests.Total_Should_ApplyTheDiscountOnce"])
            ],
            [new PackageUpgrade("Serilog", "3.1.1", "4.0.0")],
            new PullRequestDraft("fix(orders): apply the discount once", "## Summary"));
}
