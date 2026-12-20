using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Tests.Results;

public sealed class RunUsageTests : EvaluationTest
{
    private static readonly AuditFacts audit = new(
        40,
        string.Empty,
        [
            new("read_file", "Read", "Allow", "Succeeded"),
            new("write_file", "Write", "Deny", "Denied"),
            new("run_tests", "Execute", "Allow", "Failed"),
            new("run_command", "Execute", "Ask", "Denied"),
            new("run_tests", "Execute", "Allow", "Succeeded"),
        ]);

    [Fact]
    public void Usage_Should_AddUpTheRunsOfATaskThatWasContinued()
    {
        AgentResult[] runs =
        [
            new(AgentStatus.ResourceLimitReached, "The run reached its limit.", 5, reportOf(5, 1, 20_000, 900, 0.012m, seconds: 61.26)),
            new(AgentStatus.Succeeded, "Done.", 4, reportOf(6, 0, 30_000, 1_100, 0.018m, seconds: 30.5)),
        ];

        using var events = eventsWith(unreadable: 2, rejected: 1);

        var actual = RunUsage.Of(runs, audit, events, approvals: 3, simulated: false);

        actual.Should().Be(new RunUsage
        {
            Iterations = 9,
            ModelCalls = 11,
            Retries = 1,
            PromptTokens = 50_000,
            CompletionTokens = 2_000,
            TokensEstimated = false,
            Cost = 0.030m,
            Currency = "USD",
            ToolCalls = 5,
            FailedToolCalls = 1,
            RefusedToolCalls = 2,
            UnreadableToolCalls = 2,
            RejectedAnswers = 1,
            Approvals = 3,
            DurationSeconds = 91.8,
            ModelSeconds = 45.9,
            ToolSeconds = 22.9,
        });
    }

    [Fact]
    public void Usage_Should_CountTheReviewer_AndTheTokensThatTheServiceReported_AndTheFallbacksToText()
    {
        var withModelCalls = audit with
        {
            ModelCalls =
            [
                new("agent", 1_000, 100, 512, null),
                new("review", 2_000, 3_000, null, 2_500),
                new(null, 10, 5, 8, 1),
                new("review", 100, 50, null, null),
            ],
        };

        using var events = eventsWith(0, 0);

        events.Log(new(AgentEventKind.NativeToolsRefused, 1, "The service refused the tools of the request."));

        var actual = RunUsage.Of([new(AgentStatus.Succeeded, "Done.", 2, reportOf(4, 0, 3_110, 3_155, cost: null))], withModelCalls, events, 0, simulated: false);

        actual.CachedPromptTokens.Should().Be(520);
        actual.ReasoningTokens.Should().Be(2_501);
        actual.ReviewModelCalls.Should().Be(2);
        actual.ReviewTokens.Should().Be(5_150);
        actual.FallbacksToText.Should().Be(1);
        actual.UnreadableToolCalls.Should().Be(0, "a refusal of the tools is no call that the agent could not read");
    }

    [Fact]
    public void Usage_Should_HaveNoCost_WhenThePriceOfARunIsNotKnown()
    {
        AgentResult[] runs =
        [
            new(AgentStatus.ResourceLimitReached, "The run reached its limit.", 5, reportOf(5, 0, 100, 10, 0.012m)),
            new(AgentStatus.Succeeded, "Done.", 4, reportOf(6, 0, 100, 10, cost: null)),
        ];

        using var events = eventsWith(0, 0);

        var actual = RunUsage.Of(runs, audit, events, approvals: 0, simulated: false);

        actual.Cost.Should().BeNull();
        actual.Currency.Should().BeNull();
    }

    [Fact]
    public void Usage_Should_MarkTheTokensAsEstimates_WhenTheSimulatorAnswered_OrAProviderReportedNoUsage()
    {
        using var events = eventsWith(0, 0);

        AgentResult reported = new(AgentStatus.Succeeded, "Done.", 2, reportOf(2, 0, 100, 10, cost: null));
        AgentResult guessed = new(AgentStatus.Succeeded, "Done.", 2, reportOf(2, 0, 100, 10, cost: null, estimated: true));

        RunUsage.Of([reported], audit, events, 0, simulated: false).TokensEstimated.Should().BeFalse();
        RunUsage.Of([reported], audit, events, 0, simulated: true).TokensEstimated.Should().BeTrue("the simulator reports four characters as a token");
        RunUsage.Of([reported, guessed], audit, events, 0, simulated: false).TokensEstimated.Should().BeTrue("the agent estimated the tokens of a call");
    }

    [Fact]
    public void Usage_Should_CountOnlyTheToolCalls_ForATaskThatEndedBeforeItsLoopStarted()
    {
        // The tests of an engineering task did not pass before its first change, so no run has a report.
        AgentResult[] runs = [new(AgentStatus.Failed, "The tests did not pass before the first change.")];

        using var events = eventsWith(0, 0);

        var actual = RunUsage.Of(runs, audit, events, approvals: 0, simulated: true);

        actual.Should().Be(new RunUsage { TokensEstimated = true, ToolCalls = 5, FailedToolCalls = 1, RefusedToolCalls = 2 });
    }

    [Fact]
    public void ToolCounts_Should_CountTheCallsOfEveryTool_InTheOrderOfTheFirstCall() =>
        ToolCount.Of(audit.ToolCalls).Should().Equal(
            new ToolCount("read_file", 1, 0, 0),
            new ToolCount("write_file", 1, 0, 1),
            new ToolCount("run_tests", 2, 1, 0),
            new ToolCount("run_command", 1, 0, 1));

    [Fact]
    public void Usage_Should_CountTheStepsOfACompositeCall_AndTheCompositeCallOnlyWhenItRanNoStep()
    {
        var verified = new AuditFacts(
            20,
            string.Empty,
            [
                step("call-2-1.1", "build_project", ToolCallRecord.Succeeded),
                step("call-2-1.2", "run_tests", ToolCallRecord.Failed),
                composite("call-2-1", ToolCallRecord.Failed),
                composite("call-3-1", ToolCallRecord.Refused),
                new("edit_file", "Write", "Allow", ToolCallRecord.Succeeded) { Id = "call-3-2", Run = "run" },
                step("call-4-1.1", "build_project", ToolCallRecord.Succeeded),
                step("call-4-1.2", "run_tests", ToolCallRecord.Succeeded),
                step("call-4-1.3", "review_code", ToolCallRecord.Succeeded),
                composite("call-4-1", ToolCallRecord.Succeeded),
            ]);

        using var events = eventsWith(0, 0);

        var actual = RunUsage.Of([new(AgentStatus.Succeeded, "Done.", 4, reportOf(5, 0, 100, 10, cost: null))], verified, events, 0, simulated: false);

        // A composite call that ran steps counts with them; the one that was refused ran none, and counts by itself.
        // The change after the failed verification starts the round again, so the round that passed took one model call.
        actual.ToolCalls.Should().Be(7);
        actual.FailedToolCalls.Should().Be(1);
        actual.RefusedToolCalls.Should().Be(1);
        actual.VerificationRounds.Should().Be(1);
        actual.VerificationModelCalls.Should().Be(1);
        ToolCount.Of(verified.ToolCalls).Should().Contain(new ToolCount("verify_change", 3, 1, 1));
    }

    [Fact]
    public void Model_Should_BeSimulated_UnlessTheServiceOfAProviderAnswered()
    {
        new ModelDescription(ModelDescription.Responder, "gapgpt", "simulated-model").Simulated.Should().BeTrue();
        new ModelDescription(ModelDescription.Recording, "gapgpt", "simulated-model").Simulated.Should().BeTrue();
        new ModelDescription(ModelDescription.Service, "gapgpt", "gpt-4o-mini").Simulated.Should().BeFalse();

        // A workflow calls no model, so it has no tokens to estimate.
        ModelDescription.OfWorkflow.Should().Be(new ModelDescription("workflow", "none", "none"));
        ModelDescription.OfWorkflow.Simulated.Should().BeFalse();
    }

    private static ToolCallRecord step(string id, string tool, string status) =>
        new(tool, "Execute", "Allow", status) { Id = id, Run = "run", Parent = id[..id.IndexOf('.', StringComparison.Ordinal)] };

    private static ToolCallRecord composite(string id, string status) =>
        new("verify_change", "State", status == ToolCallRecord.Refused ? "Deny" : "Allow", status) { Id = id, Run = "run", Composite = true };

    private static RunReport reportOf(int modelCalls, int retries, long promptTokens, long completionTokens, decimal? cost, bool estimated = false, double seconds = 10) =>
        new(
            TimeSpan.FromSeconds(seconds),
            modelCalls,
            retries,
            TimeSpan.FromSeconds(seconds / 2),
            promptTokens,
            completionTokens,
            cost,
            "USD",
            ToolCalls: 5,
            TimeSpan.FromSeconds(seconds / 4),
            Commands: 9,
            TimeSpan.FromSeconds(seconds / 8),
            [new ModelUsage("gpt-4o", modelCalls, promptTokens, completionTokens, estimated, cost)],
            []);

    private EventRecorder eventsWith(int unreadable, int rejected)
    {
        EventRecorder events = new(PathOf("events.jsonl"), TextWriter.Null, "sample");

        for (var number = 0; number < unreadable; number++)
        {
            events.Log(new(AgentEventKind.Warning, 1, "Tool call is not valid JSON: the block is empty."));
        }

        for (var number = 0; number < rejected; number++)
        {
            events.Log(new(AgentEventKind.Warning, 1, "The task is not complete yet. Fix the following before the final answer:"));
        }

        return events;
    }
}
