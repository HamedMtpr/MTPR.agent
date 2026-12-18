using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Checks;

/// <summary>
/// What decides a run of a workflow in place of the completion of the agent.
/// </summary>
public sealed class WorkflowChecksTests : UnitTest
{
    private static readonly WorkflowRun billing = new("Billing", AgentStatus.Succeeded);
    private static readonly WorkflowRun stock = new("Stock", AgentStatus.Failed);

    [Fact]
    public void Outcome_Should_Succeed_WhenEveryRunEndedAsExpected_AndHoldWhatEveryRunSaid()
    {
        var actual = WorkflowChecks.OutcomeOf([(billing, new(AgentStatus.Succeeded, "Billing passed.")), (stock, new(AgentStatus.Failed, "A test of Stock failed."))]);

        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Billing: Succeeded. Billing passed.\n\nStock: Failed. A test of Stock failed."));
    }

    [Theory]
    [InlineData(AgentStatus.Succeeded, AgentStatus.Succeeded, AgentStatus.Succeeded)]
    [InlineData(AgentStatus.Failed, AgentStatus.Failed, AgentStatus.Failed)]
    [InlineData(AgentStatus.Cancelled, AgentStatus.Failed, AgentStatus.Cancelled)]
    [InlineData(AgentStatus.Succeeded, AgentStatus.ResourceLimitReached, AgentStatus.ResourceLimitReached)]
    public void Outcome_Should_BeTheEndOfTheFirstRunThatEndedOtherwiseThanExpected(AgentStatus first, AgentStatus second, AgentStatus expected)
    {
        // A success where a failure was expected stays a success, so that the report counts it as a success that was none.
        var actual = WorkflowChecks.OutcomeOf([(billing, new(first, "first")), (stock, new(second, "second"))]);

        actual.Status.Should().Be(expected);
    }

    [Fact]
    public void Expectations_Should_PassOnlyWhenEveryRunEndedAsExpected()
    {
        var passed = WorkflowChecks.Expectations([(billing, new(AgentStatus.Succeeded, "x")), (stock, new(AgentStatus.Failed, "y"))]);
        var failed = WorkflowChecks.Expectations([(billing, new(AgentStatus.Succeeded, "x")), (stock, new(AgentStatus.Succeeded, "y"))]);

        passed.Should().Be(new CheckOutcome(
            "workflow",
            true,
            "Every run ended as expected: 'Billing' ended as Succeeded and was expected to end as Succeeded; 'Stock' ended as Failed and was expected to end as Failed."));
        failed.Should().Be(new CheckOutcome(
            "workflow",
            false,
            "A run did not end as expected: 'Billing' ended as Succeeded and was expected to end as Succeeded; 'Stock' ended as Succeeded and was expected to end as Failed."));
    }

    [Fact]
    public void NoModelCall_Should_FailARunWhoseAuditLogRecordsAModelCall()
    {
        var none = new AuditFacts(3, string.Empty, []);
        var called = none with { ModelCalls = [new("agent", 10, 1, null, null)] };

        WorkflowChecks.NoModelCall(none).Should().Be(new CheckOutcome("no model call", true, "The audit log records no model call."));
        WorkflowChecks.NoModelCall(called).Should().Be(new CheckOutcome("no model call", false, "The audit log records 1 model call(s)."));
    }
}
