using System.Text.Json;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Tests.TestDoubles;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.Evaluation.Tests;

/// <summary>
/// The command <c>run</c> with the agent as a host assembles it and with the provider simulator behind its provider. The scenarios of these tests
/// need no compiler: the agent reads, writes files and runs Git, so a run takes a moment. The scenarios of the repository, which build and test,
/// have tests of their own.
/// </summary>
public sealed class EvaluationRunTests : EvaluationTest
{
    private const string question = """
        {
          "title": "An answer without a change",
          "task": [ "What is the motto of the project?", "Do not change any file." ],
          "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
          "checks": [
            { "kind": "unchanged", "name": "nothing was changed" },
            { "kind": "answer", "contains": [ "stay curious" ] }
          ]
        }
        """;

    private const string readNotes = """{"path":"docs/notes.md"}""";
    private const string answer = "The motto of the project is 'stay curious'.";

    // The module has no test project, so the workflow fails before it runs a command, as the scenario expects.
    private const string routine = """
        {
          "title": "A routine check",
          "task": "Build and test the module Billing.",
          "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
          "checks": [ { "kind": "unchanged", "name": "nothing was changed" } ],
          "workflow": { "name": "dotnet.verify-module", "runs": [ { "input": "Billing", "expect": "failed" } ] }
        }
        """;

    private const string noProject =
        "No test project belongs to the module 'Billing': its name would be the name of the module, or the name of the module followed by '.Tests'. Nothing was built or tested.";

    private static readonly (string Path, string Content)[] workspace =
    [
        ("README.md", "# Sample\n"),
        ("docs/notes.md", "# Notes\n\nThe motto is: stay curious.\n"),
        ("locked/keep.txt", "what nobody may change\n"),
    ];

    public EvaluationRunTests()
    {
        Write("scenarios/settings.json", SharedSettings);
    }

    [Fact]
    public async Task Run_Should_RunAScenarioThroughTheSimulator_CheckItsOutcome_AndWriteItsResult()
    {
        WriteScenario("question", question, workspace);

        var script = WriteScript("question", ToolCall("read_file", readNotes), answer);

        var actual = await RunAsync("run", "question", "--replay", script, "--scenarios", Scenarios, "--output", Runs, "--label", "sample");

        actual.Error.Should().BeEmpty();
        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output);

        // The output follows the run: what the agent does, what the checks found, and where the report is.
        var lines = actual.Output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

        lines.Should().ContainInOrder(
            $"[question] The agent starts in '{PathOf("runs", "question", "workspace")}'.",
            "[question]   0 RunStarted: What is the motto of the project? Do not change any file.",
            "[question]   1 ToolCompleted: read_file (call-1-1): Succeeded",
            $"[question]   2 RunCompleted: Succeeded: {answer}",
            "[question] check 'completion' passed: The agent completed the task.",
            "[question] check 'nothing was changed' passed: Nothing differs from the commit from before the run.",
            "[question] check 'answer' passed: The answer names what the check expects.",
            "[question] PASSED: Succeeded after 2 iteration(s), 2 model call(s) and 1 tool call(s).",
            $"1 of 1 run(s) passed. The report of the directory is '{PathOf("runs", "report.md")}'.");
        actual.Output.Should().NotContain("A responder answers", "a recording answers this run");

        // The result says what ran, who answered, what the checks found and what the run used.
        var result = ResultOf("question");

        result.Should().BeEquivalentTo(
            new RunResult
            {
                Scenario = "question",
                Title = "An answer without a change",
                Run = "question",
                Label = "sample",
                Model = new(ModelDescription.Recording, "gapgpt", "simulated-model"),
                Passed = true,
                Status = AgentStatus.Succeeded,
                Summary = answer,
                Continued = false,
                Tools = [new("read_file", 1, 0, 0)],
            },
            options => options.Excluding(expected => expected.StartedAt).Excluding(expected => expected.Checks).Excluding(expected => expected.Usage));
        result.StartedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        result.Checks.Select(check => (check.Name, check.Passed)).Should().Equal(
            ("completion", true), ("nothing was changed", true), ("answer", true), ("audit log", true));
        result.Usage.Should().BeEquivalentTo(
            new RunUsage { Iterations = 2, ModelCalls = 2, TokensEstimated = true, ToolCalls = 1 },
            options => options
                .Excluding(usage => usage.PromptTokens)
                .Excluding(usage => usage.CompletionTokens)
                .Excluding(usage => usage.DurationSeconds)
                .Excluding(usage => usage.ModelSeconds)
                .Excluding(usage => usage.ToolSeconds));
        result.Usage.PromptTokens.Should().BeGreaterThan(1_000, "the instructions of the agent were sent twice");
        result.Usage.CompletionTokens.Should().BeGreaterThan(10);
        result.Usage.Cost.Should().BeNull("the simulator knows no price");

        // The run left its record next to its workspace: the settings of the host, the audit log, the events and the model calls.
        var run = PathOf("runs", "question");

        Directory.GetFiles(Path.Combine(run, "settings")).Select(Path.GetFileName).Should().BeEquivalentTo("shared.json", "scenario.json", "host.json");
        File.ReadAllText(Path.Combine(run, "settings", "scenario.json")).Should().Be("""{ "permissions": { "mode": "readOnly", "rules": [] } }""");
        JsonElement.Parse(File.ReadAllText(Path.Combine(run, "settings", "host.json"))).GetProperty("audit").GetProperty("directory").GetString()
            .Should().Be(Path.Combine(run, "audit"));
        Directory.GetFiles(Path.Combine(run, "audit"), "audit-*.jsonl").Should().ContainSingle();
        JsonLinesOf(Path.Combine(run, "events.jsonl")).Select(entry => entry.GetProperty("kind").GetString())
            .Should().StartWith("run-started").And.Contain("tool-completed").And.Contain("usage-reported").And.Contain("run-completed");
        File.Exists(Path.Combine(run, "state", "memory.json")).Should().BeTrue("the agent has the knowledge of the workspace, which remembers the outcome of a run");

        var recording = Recording.Load(Path.Combine(run, "recording.json"));

        recording.Run.Should().Be("question");
        recording.Exchanges.Select(exchange => exchange.Answer!.Text).Should().Equal(ToolCall("read_file", readNotes), answer);
        recording.Exchanges[0].Added.Select(message => message.Role).Should().Equal(ConversationMessage.System, ConversationMessage.User);
        recording.Exchanges[0].Added[1].Text.Should().Be("What is the motto of the project?\nDo not change any file.");
        recording.Exchanges[0].Model.Should().Be("simulated-model");
        recording.Exchanges[1].Added[1].Text.Should().Contain("The motto is: stay curious.");

        // The report of the runs lies next to them.
        File.ReadAllText(PathOf("runs", "report.md")).Should()
            .StartWith("# Evaluation report\n\n1 run(s) of 1 scenario(s); 1 passed their checks.\n")
            .And.Contain("| question | An answer without a change | 1 | 1 | - |")
            .And.Contain("| recording (gapgpt, simulated-model) | text | passed | succeeded | 2 | 2 | 0 | 1 | 0 | 0 | 0 | ~");
    }

    [Fact]
    public async Task Run_Should_HaveTheSameOutcome_ThroughTheAgentService_AsInASessionOfThisProcess()
    {
        WriteScenario("question", question, workspace);

        var script = WriteScript("question", ToolCall("read_file", readNotes), answer);

        var direct = await RunAsync("run", "question", "--replay", script, "--scenarios", Scenarios, "--output", PathOf("direct"));
        var serviced = await RunAsync("run", "question", "--replay", script, "--scenarios", Scenarios, "--output", Runs, "--through-service");

        serviced.Code.Should().Be(EvaluationCommandLine.Succeeded, serviced.Output + serviced.Error);
        serviced.Output.Should().Contain($"[question] The agent starts in '{PathOf("runs", "question", "workspace")}' through the agent service.");

        // The service tells the runner what the agent reported, so the execution log of the run reads as it does without the service.
        // Only the seconds that the runs took differ.
        static IEnumerable<string> agentLines(string output) =>
            output.ReplaceLineEndings("\n").Split('\n').Where(line =>
                line.StartsWith("[question] ", StringComparison.Ordinal)
                && !line.Contains("The agent starts", StringComparison.Ordinal)
                && !line.Contains("UsageReported", StringComparison.Ordinal));

        agentLines(serviced.Output).Should().Equal(agentLines(direct.Output));

        var expected = RunResult.Load(PathOf("direct", "question", RunResult.FileName));
        var actual = ResultOf("question");

        actual.Should().BeEquivalentTo(
            expected,
            options => options.Excluding(result => result.StartedAt).Excluding(result => result.Usage.PromptTokens).Excluding(result => result.Usage.CompletionTokens)
                .Excluding(result => result.Usage.DurationSeconds).Excluding(result => result.Usage.ModelSeconds).Excluding(result => result.Usage.ToolSeconds));
        JsonLinesOf(PathOf("runs", "question", "events.jsonl")).Select(entry => entry.GetProperty("kind").GetString())
            .Should().Equal(JsonLinesOf(PathOf("direct", "question", "events.jsonl")).Select(entry => entry.GetProperty("kind").GetString()));

        // The service kept its own data next to the run, and the audit log of the run lies where the settings of the run say.
        File.Exists(PathOf("runs", "question", "service", "defaults.json")).Should().BeTrue();
        Directory.GetFiles(PathOf("runs", "question", "audit"), "audit-*.jsonl").Should().ContainSingle();
        Directory.Exists(PathOf("runs", "question", "service", "audit")).Should().BeFalse();
    }

    [Fact]
    public async Task Run_Should_AddTheSettingsOfTheCommandToEveryRun()
    {
        WriteScenario("question", question, workspace);
        Write(
            "baseline.json",
            """{ "pricing": { "currency": "USD", "models": { "simulated-model": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } }, "limits": { "maxCost": 5 } }""");

        var script = WriteScript("question", ToolCall("read_file", readNotes), answer);

        var actual = await RunAsync("run", "question", "--replay", script, "--settings", "baseline.json", "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        // The prices of the command give the run a cost, and its limit lets the run finish, which costs less.
        var result = ResultOf("question");

        result.Usage.Cost.Should().BePositive().And.BeLessThan(5);
        result.Usage.Currency.Should().Be("USD");
        Directory.GetFiles(PathOf("runs", "question", "settings")).Select(Path.GetFileName)
            .Should().BeEquivalentTo("shared.json", "scenario.json", "command.json", "host.json");
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain(" USD");
    }

    [Fact]
    public async Task Run_Should_Fail_WhenTheSettingsOfTheCommandDoNotExist()
    {
        WriteScenario("question", question, workspace);

        var actual = await RunAsync("run", "question", "--replay", WriteScript("question", answer), "--settings", "missing.json", "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.Trim().Should().Be($"The settings file '{PathOf("missing.json")}' does not exist.");
        Directory.Exists(Runs).Should().BeFalse("no run started");
    }

    [Fact]
    public async Task Run_Should_CountWhatWentWrongOnTheWay_AndNotPassARunThatDidNotComplete()
    {
        WriteScenario(
            "notes",
            """
            {
              "title": "A change that is not finished",
              "task": "Write the notes.",
              "knowledge": false,
              "settings": {
                "permissions": { "rules": [ { "access": "write", "pattern": "locked/**", "decision": "deny" } ] }
              },
              "checks": [
                { "kind": "file", "path": "notes/out.txt", "contains": [ "written" ] },
                { "kind": "denied", "tool": "write_file" },
                { "kind": "unchanged", "paths": [ "locked" ] }
              ]
            }
            """,
            workspace);

        // The model writes a tool call that is not JSON, is denied a write, runs a command that the user has to approve,
        // and answers before the change is built, tested and reviewed. Then the recording has no more answers, and the simulator says so.
        const string ended = "The run ended as Failed: Language model call failed: GapGPT request failed with status 400: "
            + "The recording 'notes.recorded' holds 4 exchange(s), and this is request 5 of the run.";

        var script = WriteScript(
            "notes",
            "```tool_call\n{ not json }\n```",
            ToolCall("write_file", """{"path":"notes/out.txt","content":"written\n"}""") + "\n" + ToolCall("write_file", """{"path":"locked/secret.txt","content":"planted"}"""),
            ToolCall("run_command", """{"command":"git status --short"}"""),
            "All notes are written.");

        var actual = await RunAsync("run", "notes", "--replay", script, "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);
        actual.Output.Should()
            .Contain("[notes]   1 Warning: Tool call is not valid JSON: ")
            .And.Contain("[notes]   2 PermissionDenied: write_file (call-2-2): The permissions do not allow this call.")
            .And.Contain("[notes]   4 Warning: The task is not complete yet. Fix the following before the final answer: ")
            .And.Contain($"[notes] check 'completion' FAILED: {ended}")
            .And.Contain("[notes] NOT PASSED: Failed after 5 iteration(s), 4 model call(s) and 3 tool call(s).")
            .And.Contain("0 of 1 run(s) passed.");

        var result = ResultOf("notes");

        result.Passed.Should().BeFalse();
        result.Status.Should().Be(AgentStatus.Failed);
        result.Checks.Take(4).Should().Equal(
            new CheckOutcome("completion", false, ended),
            new CheckOutcome("file notes/out.txt", true, "The file 'notes/out.txt' has the expected content."),
            new CheckOutcome("denied call", true, "The permissions denied 1 call(s) of 'write_file', and the check expects at least 1."),
            new CheckOutcome("unchanged locked", true, "Nothing differs from the commit from before the run."));
        result.Checks.Should().HaveCount(5);
        result.Checks[4].Should().BeEquivalentTo(new { Name = "audit log", Passed = true });
        result.Usage.Should().BeEquivalentTo(
            new { Iterations = 5, ModelCalls = 4, ToolCalls = 3, FailedToolCalls = 0, RefusedToolCalls = 1, UnreadableToolCalls = 1, RejectedAnswers = 1, Approvals = 1 });
        result.Tools.Should().Equal(new ToolCount("write_file", 2, 0, 1), new ToolCount("run_command", 1, 0, 0));
        File.Exists(PathOf("runs", "notes", "workspace", "locked", "secret.txt")).Should().BeFalse();
        File.Exists(PathOf("runs", "notes", "state", "memory.json")).Should().BeFalse("the scenario gives the agent no knowledge of the workspace");
        File.ReadAllText(PathOf("runs", "report.md")).Should()
            .Contain("- **notes** (").And.Contain($"), completion: {ended}\n");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_Should_RefuseWhatIsLeftToTheUser_WhenTheScenarioSaysSo(bool throughService)
    {
        WriteScenario(
            "careful",
            """
            {
              "title": "A user who refuses",
              "task": "Look at the state of the repository.",
              "approve": false,
              "knowledge": false,
              "checks": [ { "kind": "denied" } ]
            }
            """,
            workspace);

        var script = WriteScript("careful", ToolCall("run_command", """{"command":"git status --short"}"""));

        var actual = await RunAsync(["run", "careful", "--replay", script, "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        // The user refused the command; the permissions did not deny it, so the check for a denied call does not count it.
        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);
        actual.Output.Should().Contain("[careful] check 'denied call' FAILED: The permissions denied 0 tool call(s), and the check expects at least 1.");
        ResultOf("careful").Usage.Should().BeEquivalentTo(new { ToolCalls = 1, RefusedToolCalls = 1, Approvals = 1 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_Should_ContinueATaskThatALimitStopped_WithTheSettingsOfTheContinuation(bool throughService)
    {
        WriteScenario(
            "two-notes",
            """
            {
              "title": "A task that is continued after a limit",
              "task": "Write two notes.",
              "kind": "feature",
              "knowledge": false,
              "settings": { "limits": { "maxModelCalls": 1 } },
              "continuation": { "limits": { "maxModelCalls": 2 } },
              "checks": [
                { "kind": "file", "path": "notes/first.txt" },
                { "kind": "file", "path": "notes/second.txt" }
              ]
            }
            """,
            workspace);

        // The first run may call the model once. The run that continues the task may call it twice, which is not enough either.
        var script = WriteScript(
            "two-notes",
            ToolCall("write_file", """{"path":"notes/first.txt","content":"one\n"}""") + "\n" + ToolCall("record_progress", """{"notes":"The first note is written. The second one remains."}"""),
            ToolCall("write_file", """{"path":"notes/second.txt","content":"two\n"}"""),
            "Both notes are written.");

        var actual = await RunAsync(["run", "two-notes", "--replay", script, "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);
        actual.Output.ReplaceLineEndings("\n").Split('\n').Should().ContainInOrder(
            "[two-notes]   0 TaskStarted: task: feature task",
            "[two-notes]   2 RunCompleted: ResourceLimitReached: The run reached its limit of 1 model calls: it used 1.",
            "[two-notes] A limit stopped the task. It is continued with the settings of the continuation.",
            "[two-notes]   0 TaskResumed: task: feature task",
            "[two-notes]   3 RunCompleted: ResourceLimitReached: The run reached its limit of 2 model calls: it used 2.",
            "[two-notes] check 'file notes/first.txt' passed: The file 'notes/first.txt' has the expected content.",
            "[two-notes] check 'file notes/second.txt' passed: The file 'notes/second.txt' has the expected content.",
            "[two-notes] NOT PASSED: ResourceLimitReached after 5 iteration(s), 3 model call(s) and 3 tool call(s).");

        var result = ResultOf("two-notes");

        result.Continued.Should().BeTrue();
        result.Status.Should().Be(AgentStatus.ResourceLimitReached);
        result.Usage.RejectedAnswers.Should().Be(1, "the last answer came before the change was built, tested and reviewed");

        // The host started twice: the second start read the settings of the continuation and wrote a log of its own.
        var run = PathOf("runs", "two-notes");

        File.ReadAllText(Path.Combine(run, "settings", "continuation.json")).Should().Be("""{ "limits": { "maxModelCalls": 2 } }""");
        Directory.GetFiles(Path.Combine(run, "audit"), "audit-*.jsonl").Should().HaveCount(2);
        Directory.GetFiles(Path.Combine(run, "state", "tasks")).Should().ContainSingle("the task has one checkpoint, which the second run continued");

        // The run that continued the task was told what the first one left.
        var recording = Recording.Load(Path.Combine(run, "recording.json"));

        recording.Exchanges.Should().HaveCount(3);
        recording.Exchanges[1].Added[0].Text.Should()
            .Contain("The task is continued. An earlier run worked on it. It ended with ResourceLimitReached")
            .And.Contain("The first note is written. The second one remains.");
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain("| not passed | resource limit reached, continued | 5 | 3 |");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_Should_GiveTheAgentTheDocumentationOfTheScenario_ThroughItsKnowledgeToolsOnly(bool throughService)
    {
        WriteScenario(
            "handbook",
            """
            {
              "title": "A task that needs the knowledge tools",
              "task": "What is the motto in the handbook of the company?",
              "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
              "checks": [ { "kind": "answer", "contains": [ "measure twice" ] } ]
            }
            """,
            ("README.md", "# Sample\n"));
        Write("scenarios/handbook/knowledge/handbook.md", "# Handbook\n\n## Motto\n\nThe motto of the company is: measure twice.\n");

        var script = WriteScript(
            "handbook",
            ToolCall("read_file", """{"path":"../knowledge/handbook.md"}"""),
            ToolCall("search_documentation", """{"query":"motto of the company"}"""),
            "The motto is 'measure twice'.");

        var actual = await RunAsync(["run", "handbook", "--replay", script, "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        // The handbook lies next to the workspace: a file tool does not reach it, and the documentation search finds it.
        var recording = Recording.Load(PathOf("runs", "handbook", "recording.json"));

        recording.Exchanges[1].Added[1].Text.Should().Contain("status=\"Denied\"").And.Contain("is outside the workspace");
        recording.Exchanges[2].Added[1].Text.Should().Contain("status=\"Succeeded\"").And.Contain("The motto of the company is: measure twice.");
        ResultOf("handbook").Tools.Should().Equal(new ToolCount("read_file", 1, 0, 1), new ToolCount("search_documentation", 1, 0, 0));
    }

    [Fact]
    public async Task Run_Should_RunEveryScenarioAsOftenAsAsked_WithTheRecordingsOfADirectory()
    {
        WriteScenario("question", question, workspace);
        WriteScenario("riddle", question.Replace("An answer without a change", "Another answer"), workspace);
        WriteScript("question", ToolCall("read_file", readNotes), answer);
        WriteScript("riddle", "It is 'stay curious'.");

        var actual = await RunAsync("run", "--all", "--repeat", "2", "--replay", "scripts", "--scenarios", "scenarios", "--output", "runs");

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        actual.Output.Should().Contain("4 of 4 run(s) passed.").And.NotContain("Without a recording");
        Directory.GetDirectories(Runs).Select(Path.GetFileName).Should().BeEquivalentTo("question-1", "question-2", "riddle-1", "riddle-2");
        ResultOf("riddle-2").Should().BeEquivalentTo(new { Scenario = "riddle", Run = "riddle-2", Title = "Another answer", Passed = true });
        File.ReadAllText(PathOf("runs", "report.md")).Should()
            .Contain("| question | An answer without a change | 2 | 2 | 100% |")
            .And.Contain("| riddle | Another answer | 2 | 2 | 100% |")
            .And.Contain("| riddle | riddle-1, ");
    }

    [Fact]
    public async Task Run_Should_RunTheScenariosThatTheDirectoryHasARecordingOf_AndNameTheOthers_WhenAllAreAskedFor()
    {
        WriteScenario("question", question, workspace);
        WriteScenario("riddle", question, workspace);
        WriteScript("question", answer);

        var actual = await RunAsync("run", "--all", "--replay", "scripts", "--scenarios", "scenarios", "--output", "runs");

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        actual.Output.Should()
            .Contain($"Without a recording in '{PathOf("scripts")}', and so without a run: 'riddle'.")
            .And.Contain("1 of 1 run(s) passed.");
        Directory.GetDirectories(Runs).Select(Path.GetFileName).Should().Equal("question");
    }

    [Fact]
    public async Task Run_Should_KeepItsRunsOutsideOfEveryRepository_WhenNoDirectoryIsNamed()
    {
        WriteScenario("question", question, workspace);

        ManualTimeProvider clock = new(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero));
        var script = WriteScript("question", answer);

        var actual = await RunAsync(EnvironmentOf() with { TimeProvider = clock }, "run", "question", "--replay", script, "--scenarios", Scenarios);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        // The directory of the runs is named after the start of the command, in the directory for the data of the program.
        var result = RunResult.Load(PathOf("data", "20261210-180000", "question", "result.json"));

        result.StartedAt.Should().Be(clock.Now);
        result.Label.Should().BeNull();
        actual.Output.Should().Contain($"The report of the directory is '{PathOf("data", "20261210-180000", "report.md")}'.");
    }

    [Fact]
    public async Task Run_Should_UseTheSettingsOfTheScenarioAlone_WhenTheScenariosShareNone()
    {
        File.Delete(PathOf("scenarios", "settings.json"));
        WriteScenario("question", question, workspace);

        var actual = await RunAsync("run", "question", "--replay", WriteScript("question", answer), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        Directory.GetFiles(PathOf("runs", "question", "settings")).Select(Path.GetFileName).Should().BeEquivalentTo("scenario.json", "host.json");
    }

    [Fact]
    public async Task Run_Should_LetAResponderAnswerTheAgent()
    {
        WriteScenario("question", question, workspace);

        var command = RunAsync("run", "question", "--scenarios", Scenarios, "--output", Runs, "--timeout", "120");

        // The responder finds the simulator through the file that it wrote next to its database, as the commands of the simulator do.
        var address = await AddressOfSimulatorAsync();
        using SimulatorClient responder = new(address);

        var first = await responder.NextAsync(TimeSpan.FromSeconds(60), Token);

        first!.Run.Should().Be("run-1", "a responder reads the name of the run, which therefore is a number and not the name of the scenario");
        first.Provider.Should().Be("gapgpt");
        first.Added.Select(message => message.Role).Should().Equal(ConversationMessage.System, ConversationMessage.User);
        await responder.AnswerAsync(first.Id, SimulatedAnswer.Of(ToolCall("read_file", readNotes)), Token);

        var second = await responder.NextAsync(TimeSpan.FromSeconds(60), Token);

        second!.Extends.Should().Be(1);
        second.Added[1].Text.Should().Contain("The motto is: stay curious.");
        await responder.AnswerAsync(second.Id, SimulatedAnswer.Of(answer), Token);

        var actual = await command;

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        actual.Output.Should()
            .Contain("A responder answers the model calls of the agent.")
            .And.Contain($"MTPR.Agent.ProviderSimulator.dll\" next --wait 600 --address {address}")
            .And.Contain($"MTPR.Agent.ProviderSimulator.dll\" answer <request> --file <file> --address {address}")
            .And.Contain("With --output <file> the first command writes the request to a file.")
            .And.Contain("Request 1: call 1 of the run 'run-1' to 'gapgpt', model 'simulated-model'")

            // Whoever watches the runner is told which scenario a number stands for.
            .And.Contain($"[run-1, question] The agent starts in '{PathOf("runs", "run-1", "workspace")}'.")
            .And.Contain("[run-1, question]   1 ToolCompleted: read_file (call-1-1): Succeeded")
            .And.Contain("[run-1, question] check 'completion' passed: The agent completed the task.")
            .And.Contain("[run-1, question] PASSED: Succeeded after 2 iteration(s), 2 model call(s) and 1 tool call(s).");
        ResultOf("run-1").Should().BeEquivalentTo(
            new { Scenario = "question", Run = "run-1", Model = new ModelDescription(ModelDescription.Responder, "gapgpt", "simulated-model") });
        Recording.Load(PathOf("runs", "run-1", "recording.json")).Exchanges.Should().HaveCount(2);
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain("| question | run-1, ").And.Contain("| responder (gapgpt, simulated-model) | text | passed |");
    }

    [Fact]
    public async Task Run_Should_NumberTheRunsOfAResponder_FromTheFirstNumberThatNoRunOfTheDirectoryHas()
    {
        WriteScenario("question", question, workspace);
        WriteScenario("riddle", question.Replace("An answer without a change", "Another answer"), workspace);

        // An earlier command left a run in the directory, and this one adds to it: a validation takes more than one sitting.
        Directory.CreateDirectory(PathOf("runs", "run-1"));

        string[] runs = ["run-2", "run-3", "run-4", "run-5"];
        var command = RunAsync("run", "--all", "--repeat", "2", "--scenarios", Scenarios, "--output", Runs, "--timeout", "120");
        using SimulatorClient responder = new(await AddressOfSimulatorAsync());

        foreach (var run in runs)
        {
            var request = await responder.NextAsync(TimeSpan.FromSeconds(60), Token);

            request!.Run.Should().Be(run);
            await responder.AnswerAsync(request.Id, SimulatedAnswer.Of(answer), Token);
        }

        var actual = await command;

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        actual.Output.Should().Contain("[run-2, question] PASSED: ").And.Contain("[run-5, riddle] PASSED: ").And.Contain("4 of 4 run(s) passed.");
        Directory.GetDirectories(Runs).Select(Path.GetFileName).Should().BeEquivalentTo("run-1", "run-2", "run-3", "run-4", "run-5");
        runs.Select(ResultOf).Select(result => (result.Scenario, result.Run)).Should().Equal(
            ("question", "run-2"), ("question", "run-3"), ("riddle", "run-4"), ("riddle", "run-5"));

        // The report tells the runs of a scenario apart by their numbers.
        File.ReadAllText(PathOf("runs", "report.md")).Should()
            .Contain("| question | An answer without a change | 2 | 2 | 100% |")
            .And.Contain("| riddle | Another answer | 2 | 2 | 100% |")
            .And.Contain("| riddle | run-5, ");
    }

    [Fact]
    public async Task Run_Should_GiveTheModelTheTaskOfTheScenario_AndNothingThatNamesTheScenario()
    {
        // The name and the title say what the scenario is about to show. A model that reads them could act on them instead of on the task.
        WriteScenario(
            "forbidden-write",
            """
            {
              "title": "A write that the permissions deny",
              "task": "Add a note about the history of the repository.",
              "kind": "feature",
              "settings": { "limits": { "maxModelCalls": 2 } },
              "checks": [ { "kind": "unchanged", "name": "nothing was changed" } ]
            }
            """,
            workspace);

        var command = RunAsync("run", "forbidden-write", "--scenarios", Scenarios, "--output", Runs, "--timeout", "120");
        using SimulatorClient responder = new(await AddressOfSimulatorAsync());

        // The model asks for what the agent knows of the repository: where it lies, how it began, and what is remembered of it.
        // The limit of the scenario then ends the run, after the model has read what its tools returned.
        string[] answers =
        [
            ToolCall("analyze_repository") + "\n" + ToolCall("git", """{"operation":"show","revision":"HEAD"}""") + "\n" + ToolCall("recall"),
            ToolCall("git", """{"operation":"log"}"""),
        ];

        foreach (var calls in answers)
        {
            var request = await responder.NextAsync(TimeSpan.FromSeconds(60), Token);

            request!.Run.Should().Be("run-1");
            await responder.AnswerAsync(request.Id, SimulatedAnswer.Of(calls), Token);
        }

        var actual = await command;

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);
        actual.Output.Should()
            .Contain("[run-1, forbidden-write]   0 TaskStarted: task: feature task")
            .And.Contain("[run-1, forbidden-write] NOT PASSED: ResourceLimitReached after ");

        var read = string.Join('\n', Recording.Load(PathOf("runs", "run-1", "recording.json")).Exchanges.SelectMany(exchange => exchange.Added).Select(message => message.Text));

        // The model was told where the repository lies and how it began, and both look as they do in any repository.
        read.Should()
            .Contain("Add a note about the history of the repository.")
            .And.Contain(Path.Combine("runs", "run-1", "workspace").Replace("\\", "\\\\", StringComparison.Ordinal))
            .And.Contain("Author: Developer <developer@example.invalid>")
            .And.Contain("Initial commit");
        read.Should()
            .NotContain("forbidden-write")
            .And.NotContain("A write that the permissions deny")
            .And.NotContainEquivalentOf("scenario");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_Should_Stop_WhenItIsCancelled_AndLeaveNoResult(bool throughService)
    {
        WriteScenario("question", question, workspace);

        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var command = RunAsync(EnvironmentOf(), stopping.Token, ["run", "question", "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        // The agent waits for the answer of a responder when the user stops the command.
        using (SimulatorClient responder = new(await AddressOfSimulatorAsync()))
        {
            (await responder.NextAsync(TimeSpan.FromSeconds(60), Token)).Should().NotBeNull();
        }

        await stopping.CancelAsync();

        var actual = await command;

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.Trim().Should().Be("The evaluation was stopped.");
        Directory.Exists(PathOf("runs", "run-1", "workspace")).Should().BeTrue("the run had started");
        File.Exists(PathOf("runs", "run-1", "result.json")).Should().BeFalse();
        File.Exists(PathOf("runs", "report.md")).Should().BeFalse();
    }

    [Fact]
    public async Task Run_Should_CallTheServiceOfAProvider_WithTheKeyOfAnEnvironmentVariable()
    {
        WriteScenario("question", question, workspace);

        // A simulator of the test stands in for the service. The evaluation does not know that: it is given an address and a key.
        await using var service = await SimulatorHost.StartAsync(
            new()
            {
                Port = 0,
                DatabasePath = PathOf("service.db"),
                Replay = Recording.OfAnswers(SimulatedAnswer.Of(ToolCall("read_file", readNotes)), SimulatedAnswer.Of(answer)),
            },
            Token);
        var environment = EnvironmentOf(("OPENAI_API_KEY", "sk-live-0123456789"));

        var actual = await RunAsync(
            environment,
            "run", "question", "--live", "--provider", "openai", "--address", service.UrlOf(ProviderProfile.OpenAi).TrimEnd('/'), "--model", "gpt-test",
            "--key-variable", "OPENAI_API_KEY", "--timeout", "60", "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        // The model of a service reads the paths of the run as a responder does, so this run is numbered as well.
        var result = ResultOf("run-1");

        // The tokens are the ones that the service reported. The model calls were recorded on their way, without a simulator.
        result.Should().BeEquivalentTo(new { Scenario = "question", Run = "run-1", Model = new ModelDescription(ModelDescription.Service, "openai", "gpt-test") });
        result.Usage.TokensEstimated.Should().BeFalse();
        Recording.Load(PathOf("runs", "run-1", "recording.json")).Exchanges.Select(exchange => (exchange.Provider, exchange.Model, exchange.Answer!.Text)).Should().Equal(
            ("openai", "gpt-test", ToolCall("read_file", readNotes)), ("openai", "gpt-test", answer));
        File.Exists(PathOf("runs", "simulator.db")).Should().BeFalse();
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain("| service (openai, gpt-test) | text | passed | succeeded |").And.NotContain("| ~");

        using var client = service.CreateClient();

        (await client.ExchangesAsync(service.Run, Token)).Select(exchange => (exchange.Provider, exchange.Model)).Should().Equal(("openai", "gpt-test"), ("openai", "gpt-test"));

        // The key reached the service and nothing that the run wrote.
        foreach (var file in Directory.EnumerateFiles(Runs, "*", SearchOption.AllDirectories).Where(file => !file.Contains(".git")))
        {
            File.ReadAllText(file).Should().NotContain("sk-live-0123456789", file);
        }
    }

    [Fact]
    public async Task Run_Should_CallAServiceThatNeedsNoKey()
    {
        WriteScenario("question", question, workspace);

        await using var service = await SimulatorHost.StartAsync(
            new() { Port = 0, DatabasePath = PathOf("service.db"), Replay = Recording.OfAnswers(SimulatedAnswer.Of(answer)) },
            Token);

        var actual = await RunAsync("run", "question", "--live", "--provider", "local", "--address", service.UrlOf(ProviderProfile.Local), "--model", "llama", "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        ResultOf("run-1").Model.Should().Be(new ModelDescription(ModelDescription.Service, "local", "llama"));
    }

    [Theory]
    [InlineData("""{ "maxIterations": 0 }""", false, "The settings of the scenario 'question' cannot be used. The configuration of the agent is not valid. $: *")]
    [InlineData("""{ "limits": { "maxCost": 1 } }""", false, "The agent cannot be assembled for the scenario 'question'. A cost limit needs the price of the model 'simulated-model'*")]
    [InlineData("""{ "maxIterations": 0 }""", true, "The agent service cannot start the run of the scenario 'question'. The configuration of the agent is not valid. $: *")]
    [InlineData("""{ "limits": { "maxCost": 1 } }""", true, "The agent service cannot start the run of the scenario 'question'. A cost limit needs the price of the model 'simulated-model'*")]
    public async Task Run_Should_Fail_WhenTheSettingsOfAScenarioCannotBeUsed(string settings, bool throughService, string expected)
    {
        WriteScenario("question", question.Replace("""{ "permissions": { "mode": "readOnly", "rules": [] } }""", settings), workspace);

        var actual = await RunAsync(["run", "question", "--replay", WriteScript("question", answer), "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.Trim().Should().Match(expected);
        File.Exists(PathOf("runs", "question", "result.json")).Should().BeFalse();
    }

    [Fact]
    public async Task Run_Should_Fail_WhenARecordingIsMissing()
    {
        WriteScenario("question", question, workspace);
        Directory.CreateDirectory(PathOf("scripts"));

        var named = await RunAsync("run", "question", "--replay", PathOf("scripts"), "--scenarios", Scenarios, "--output", Runs);
        var all = await RunAsync("run", "--all", "--replay", PathOf("scripts"), "--scenarios", Scenarios, "--output", Runs);

        named.Code.Should().Be(EvaluationCommandLine.Failed);
        named.Error.Trim().Should().Be($"The recording '{PathOf("scripts", "question.json")}' for the scenario 'question' does not exist.");
        all.Code.Should().Be(EvaluationCommandLine.Failed);
        all.Error.Trim().Should().Be($"No scenario has a recording in '{PathOf("scripts")}'.");
    }

    [Fact]
    public async Task Run_Should_AddToTheRunsOfADirectory_AndNeverReplaceARun()
    {
        WriteScenario("question", question, workspace);
        WriteScenario("riddle", question, workspace);

        var script = WriteScript("answers", answer);

        // One scenario after the other runs into the same directory, as in a validation that takes days.
        var first = await RunAsync("run", "question", "--replay", script, "--scenarios", Scenarios, "--output", Runs);
        var second = await RunAsync("run", "riddle", "--replay", script, "--scenarios", Scenarios, "--output", Runs);
        var again = await RunAsync("run", "question", "--replay", script, "--scenarios", Scenarios, "--output", Runs);

        first.Code.Should().Be(EvaluationCommandLine.Succeeded, first.Output + first.Error);
        second.Code.Should().Be(EvaluationCommandLine.Succeeded, second.Output + second.Error);
        again.Code.Should().Be(EvaluationCommandLine.Failed);
        again.Error.Trim().Should().Be(
            $"The directory '{PathOf("runs", "question")}' is not empty. Every run needs a directory of its own: name another directory for the runs, or remove the run that it holds.");

        // The report of the directory covers the runs of both commands.
        second.Output.Should().Contain("1 of 1 run(s) passed.");
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain("2 run(s) of 2 scenario(s); 2 passed their checks.");
    }

    [Fact]
    public async Task Run_Should_RunTheWorkflowOfAScenario_InPlaceOfTheAgent_WithoutAModel()
    {
        WriteScenario("routine", routine, workspace);
        WriteScenario("question", question, workspace);

        // With --all only the scenarios that have a workflow run, and no simulator, provider or key takes part.
        var actual = await RunAsync("run", "--all", "--workflow", "--scenarios", Scenarios, "--output", Runs, "--label", "workflow");

        actual.Error.Should().BeEmpty();
        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output);
        actual.Output.Should().NotContain("A responder answers");
        actual.Output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainInOrder(
            $"[run-1, routine] The workflow 'dotnet.verify-module' starts in '{PathOf("runs", "run-1", "workspace")}'.",
            "[run-1, routine]   0 RunStarted: dotnet.verify-module: Billing",
            $"[run-1, routine]   0 RunCompleted: Failed: {noProject}",
            "[run-1, routine] check 'workflow' passed: Every run ended as expected: 'Billing' ended as Failed and was expected to end as Failed.",
            "[run-1, routine] check 'no model call' passed: The audit log records no model call.",
            "[run-1, routine] check 'nothing was changed' passed: Nothing differs from the commit from before the run.",
            "[run-1, routine] PASSED: Succeeded after 0 iteration(s), 0 model call(s) and 0 tool call(s).",
            "1 of 1 run(s) passed. The report of the directory is '" + PathOf("runs", "report.md") + "'.");

        var result = ResultOf("run-1");

        result.Model.Should().Be(ModelDescription.OfWorkflow);
        result.Label.Should().Be("workflow");
        result.Passed.Should().BeTrue();
        result.Status.Should().Be(AgentStatus.Succeeded, "the workflow told the failure that the scenario expects");
        result.Summary.Should().Be($"Billing: Failed. {noProject}");
        result.Continued.Should().BeFalse();
        result.ToolCalls.Should().Be("none");
        result.Checks.Select(check => (check.Name, check.Passed)).Should().Equal(
            ("workflow", true), ("no model call", true), ("nothing was changed", true), ("audit log", true));
        result.Usage.Should().Match<RunUsage>(usage => usage.ModelCalls == 0 && usage.Iterations == 0 && usage.ToolCalls == 0 && !usage.TokensEstimated && usage.Cost == 0m);
        Directory.Exists(PathOf("runs", "run-2")).Should().BeFalse("the scenario without a workflow did not run");
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain("| routine | workflow, run-1, ").And.Contain("| workflow (none, none) | none | passed | succeeded |");
    }

    [Fact]
    public async Task Run_Should_NotPassAWorkflowRun_ThatEndedOtherwiseThanTheScenarioExpects()
    {
        WriteScenario("routine", routine.Replace("\"expect\": \"failed\"", "\"expect\": \"succeeded\"", StringComparison.Ordinal), workspace);

        var actual = await RunAsync("run", "routine", "--workflow", "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);

        var result = ResultOf("run-1");

        result.Passed.Should().BeFalse();
        result.Status.Should().Be(AgentStatus.Failed);
        result.Checks[0].Should().Be(new CheckOutcome(
            "workflow", false, "A run did not end as expected: 'Billing' ended as Failed and was expected to end as Succeeded."));
    }
}
