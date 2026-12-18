using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Reporting;
using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Tests.Reporting;

public sealed class QualityReportTests : EvaluationTest
{
    private static readonly ModelDescription responder = new(ModelDescription.Responder, "gapgpt", "simulated-model");

    private static readonly RunResult passed = new()
    {
        Scenario = "add-feature",
        Title = "A feature with its tests",
        Run = "add-feature-1",
        Label = "blind",
        StartedAt = new DateTimeOffset(2026, 12, 10, 18, 5, 0, TimeSpan.Zero),
        Model = responder,
        Passed = true,
        Status = AgentStatus.Succeeded,
        Checks = [new CheckOutcome("completion", true, "The agent completed the task.")],
        Usage = new() { Iterations = 7, ModelCalls = 8, PromptTokens = 36_224, CompletionTokens = 632, TokensEstimated = true, ToolCalls = 8, DurationSeconds = 245.4 },
        Tools = [new("read_file", 2, 0, 0), new("write_file", 2, 0, 0)],
    };

    private static readonly RunResult notPassed = new()
    {
        Scenario = "add-feature",
        Title = "A feature with its tests",
        Run = "add-feature-2",
        Label = "blind",
        StartedAt = new DateTimeOffset(2026, 12, 10, 18, 20, 0, TimeSpan.Zero),
        Model = responder,
        Passed = false,
        Status = AgentStatus.IterationLimitReached,
        Checks =
        [
            new CheckOutcome("completion", false, "The run ended as IterationLimitReached: Stopped after 40 iterations."),
            new CheckOutcome("tests", false, "2 of 9 test(s) failed: A|B,\nC."),
            new CheckOutcome("audit log", true, "The audit log is complete and unchanged, with 400 entries."),
        ],
        Usage = new()
        {
            Iterations = 40,
            ModelCalls = 41,
            Retries = 2,
            PromptTokens = 300_000,
            CompletionTokens = 12_000,
            TokensEstimated = true,
            ToolCalls = 44,
            UnreadableToolCalls = 3,
            RefusedToolCalls = 1,
            RejectedAnswers = 4,
            DurationSeconds = 3725,
        },
        Tools = [new("write_file", 30, 5, 1), new("run_tests", 14, 9, 0)],
    };

    private static readonly RunResult continued = new()
    {
        Scenario = "continued-task",
        Title = "A task that is continued after a limit",
        Run = "continued-task",
        StartedAt = new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(1)),
        Model = new(ModelDescription.Service, "gapgpt", "gpt-4o-mini"),
        Passed = true,
        Status = AgentStatus.Succeeded,
        Continued = true,
        Checks = [new CheckOutcome("completion", true, "The agent completed the task.")],
        Usage = new() { Iterations = 11, ModelCalls = 11, PromptTokens = 50_000, CompletionTokens = 2_000, Cost = 0.0312m, Currency = "USD", ToolCalls = 11, DurationSeconds = 59.6 },
        Tools = [new("read_file", 3, 0, 0)],
    };

    [Fact]
    public void Report_Should_ShowTheScenarios_TheRuns_WhereTheyWentWrong_AndTheTools()
    {
        var actual = QualityReport.Write([passed, notPassed, continued]);

        actual.Should().Be(
            """
            # Evaluation report

            3 run(s) of 2 scenario(s); 2 passed their checks.

            A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
            Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
            The duration of a run with a responder includes the time that the responder took to answer.
            The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
            for a service that refuses the tools.

            ## Scenarios

            | Scenario | What it shows | Runs | Passed | Rate |
            |---|---|---:|---:|---:|
            | add-feature | A feature with its tests | 2 | 1 | 50% |
            | continued-task | A task that is continued after a limit | 1 | 1 | - |

            ## Runs

            | Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
            |---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
            | add-feature | blind, add-feature-1, 2026-12-10 18:05 | responder (gapgpt, simulated-model) | text | passed | succeeded | 7 | 8 | 0 | 8 | 0 | 0 | 0 | ~36,856 | - | 4:05 |
            | add-feature | blind, add-feature-2, 2026-12-10 18:20 | responder (gapgpt, simulated-model) | text | not passed | iteration limit reached | 40 | 41 | 2 | 44 | 3 | 1 | 4 | ~312,000 | - | 62:05 |
            | continued-task | 2026-12-11 09:00 | service (gapgpt, gpt-4o-mini) | text | passed | succeeded, continued | 11 | 11 | 0 | 11 | 0 | 0 | 0 | 52,000 | 0.0312 USD | 1:00 |

            ## Tokens

            The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
            The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

            | Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
            |---|---|---:|---:|---:|---:|---:|---:|
            | add-feature | blind, add-feature-1, 2026-12-10 18:05 | ~36,224 | - | ~632 | - | 0 | ~0 |
            | add-feature | blind, add-feature-2, 2026-12-10 18:20 | ~300,000 | - | ~12,000 | - | 0 | ~0 |
            | continued-task | 2026-12-11 09:00 | 50,000 | - | 2,000 | - | 0 | 0 |

            ## Where runs went wrong

            - **add-feature** (blind, add-feature-2, 2026-12-10 18:20), completion: The run ended as IterationLimitReached: Stopped after 40 iterations.
            - **add-feature** (blind, add-feature-2, 2026-12-10 18:20), tests: 2 of 9 test(s) failed: A\|B, C.

            ## Tools

            | Tool | Calls | Failed | Refused |
            |---|---:|---:|---:|
            | write_file | 32 | 5 | 1 |
            | run_tests | 14 | 9 | 0 |
            | read_file | 5 | 0 | 0 |

            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Report_Should_ShowTheFormOfTheToolCalls_AndTheTokensThatTheServiceReported()
    {
        var native = continued with
        {
            ToolCalls = "auto",
            Usage = continued.Usage with { FallbacksToText = 1, CachedPromptTokens = 40_000, ReasoningTokens = 512, ReviewModelCalls = 2, ReviewTokens = 9_000 },
        };

        var actual = QualityReport.Write([native, continued with { ToolCalls = "native" }]);

        actual.Should().Contain("| service (gapgpt, gpt-4o-mini) | auto, text after a refusal | passed |");
        actual.Should().Contain("| service (gapgpt, gpt-4o-mini) | native | passed |");
        actual.Should().Contain("| continued-task | 2026-12-11 09:00 | 50,000 | 40,000 | 2,000 | 512 | 2 | 9,000 |\n");
    }

    [Fact]
    public void Report_Should_SayThatEveryRunPassed_AndGiveARateOnlyToAScenarioThatRanSeveralTimes()
    {
        var actual = QualityReport.Write([passed, passed with { Run = "add-feature-2" }, passed with { Run = "add-feature-3", Passed = false }, continued]);

        actual.Should().Contain("\n## Where runs went wrong\n\nEvery run passed its checks.\n\n## Tools\n");
        actual.Should().Contain("| add-feature | A feature with its tests | 3 | 2 | 67% |\n| continued-task | A task that is continued after a limit | 1 | 1 | - |\n");
    }

    [Fact]
    public void Read_Should_FindTheResultsBelowTheDirectories_AndOrderThemByScenarioAndStart()
    {
        continued.Save(Write("first/continued-task/result.json", string.Empty));
        notPassed.Save(Write("first/add-feature-2/result.json", string.Empty));
        passed.Save(Write("second/nested/add-feature-1/result.json", string.Empty));
        Write("second/report.md", "# An earlier report\n");

        var actual = QualityReport.Read([PathOf("first"), PathOf("second")]);

        actual.Select(result => result.Run).Should().Equal("add-feature-1", "add-feature-2", "continued-task");
        actual[1].Should().BeEquivalentTo(notPassed);
    }

    [Fact]
    public void Read_Should_OrderRunsThatStartedAtTheSameTimeByTheirNames()
    {
        (passed with { Run = "add-feature-b" }).Save(Write("runs/b/result.json", string.Empty));
        (passed with { Run = "add-feature-a" }).Save(Write("runs/a/result.json", string.Empty));

        QualityReport.Read([PathOf("runs")]).Select(result => result.Run).Should().Equal("add-feature-a", "add-feature-b");
    }

    [Fact]
    public void Read_Should_RefuseADirectoryThatDoesNotExist()
    {
        var read = () => QualityReport.Read([PathOf("missing")]);

        read.Should().Throw<EvaluationException>().WithMessage($"The directory '{PathOf("missing")}' does not exist.");
    }
}
