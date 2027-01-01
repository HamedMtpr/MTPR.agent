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
                {
                    FailedIdentities = [TestOf("Shop.Tests.OrderTests.Total_Should_ApplyTheDiscountOnce")]
                }
            ],
            [new PackageUpgrade("Serilog", "3.1.1", "4.0.0")],
            new PullRequestDraft("fix(orders): apply the discount once", "## Summary"));

    /// <param name="name">The displayed name: the method behind the full name of its class, with the arguments of a case.</param>
    /// <param name="testCase">What tells the case from another one of the same name.</param>
    /// <returns>A test of the project Shop.Tests.</returns>
    public static TestIdentity TestOf(string name, string testCase = "") =>
        new("tests/Shop.Tests/bin/Debug/net10.0/Shop.Tests.dll", name.Split('(')[0], name, testCase);

    /// <returns>A run of every test, or of those that a filter chose, in which the given tests failed.</returns>
    public static TestRunRecord FailedRun(int changesBefore, string filter, params TestIdentity[] failed) =>
        new(changesBefore, string.Empty, filter, false, failed.Length, [.. failed.Select(test => test.Name).Distinct()]) { FailedIdentities = failed };

    /// <summary>
    /// Changes the code and runs every test. The workspace has the given tests, and each of them passes.
    /// </summary>
    public static void PassEveryTest(CodingSession session, params TestIdentity[] tests)
    {
        session.RecordChange("src/Order.cs");
        RunEveryTest(session, tests);
    }

    /// <summary>
    /// Runs every test of the code as it is. The workspace has the given tests, and each of them passes.
    /// </summary>
    public static void RunEveryTest(CodingSession session, params TestIdentity[] tests)
    {
        session.RecordTests(true, tests.Length);
        session.RecordTestRun(
            new(session.ChangedPaths.Count, string.Empty, string.Empty, true, tests.Length, []),
            tests.Select(test => test.Name),
            tests);
    }
}
