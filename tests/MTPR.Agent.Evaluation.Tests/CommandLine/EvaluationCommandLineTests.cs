using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.Evaluation.Tests.CommandLine;

/// <summary>
/// The commands as a user types them, without a run of the agent.
/// </summary>
public sealed class EvaluationCommandLineTests : EvaluationTest
{
    private const string question = """
        {
          "title": "An answer without a change",
          "task": "What is the motto?",
          "checks": [ { "kind": "unchanged" } ]
        }
        """;

    private const string hint = "The command 'help' explains the commands.";

    private const string workflowOptions =
        "A workflow calls no model and runs in this process, so the option --workflow goes with none of the options --live, --replay, "
        + "--provider, --model, --address, --key-variable, --timeout, --port and --through-service.";

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    public async Task Help_Should_ExplainTheCommands(string command)
    {
        var actual = await RunAsync(command);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded);
        actual.Output.Trim().Should().Be(EvaluationCommandLine.Usage);
        actual.Output.Should().Contain("run <scenario>... | --all").And.Contain("probe <provider>").And.Contain("report <directory>...");
        actual.Error.Should().BeEmpty();
    }

    [Theory]
    [InlineData(new string[0], "A command is missing.")]
    [InlineData(new[] { "evaluate" }, "The command 'evaluate' is not known.")]
    [InlineData(new[] { "list", "--verbose" }, "The option '--verbose' is not known for this command.")]
    [InlineData(new[] { "list", "--scenarios" }, "The option '--scenarios' needs a value.")]
    [InlineData(new[] { "report" }, "The command needs the directory of the runs.")]
    [InlineData(new[] { "probe" }, "The command needs the name of a provider.")]
    [InlineData(new[] { "probe", "gapgpt", "--address", "api.gapgpt.app/v1" }, "'api.gapgpt.app/v1' is not the address of a service.")]
    [InlineData(new[] { "probe", "gapgpt", "--address", "ftp://api.gapgpt.app/v1/" }, "'ftp://api.gapgpt.app/v1/' is not the address of a service.")]
    [InlineData(new[] { "probe", "gapgpt", "--timeout", "0" }, "The value of the option '--timeout' is a number from 1.")]
    [InlineData(new[] { "probe", "gapgpt", "--timeout", "soon" }, "The value 'soon' of the option '--timeout' is not a whole number.")]
    public async Task Command_Should_SayWhatIsWrongWithACommandLine(string[] arguments, string expected)
    {
        var actual = await RunAsync(arguments);

        actual.Code.Should().Be(EvaluationCommandLine.Misused);
        actual.Error.ReplaceLineEndings("\n").Should().Be($"{expected}\n{hint}\n");
        actual.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData(new string[0], "The command needs the names of the scenarios to run, or the option --all.")]
    [InlineData(new[] { "question", "--all" }, "The command needs the names of the scenarios to run, or the option --all.")]
    [InlineData(new[] { "question", "--repeat", "0" }, "The value of the option '--repeat' is a number from 1.")]
    [InlineData(new[] { "question", "--timeout", "-5" }, "The value of the option '--timeout' is a number from 1.")]
    [InlineData(new[] { "question", "--live", "--replay", "recordings" }, "The options --replay and --port belong to the provider simulator, and the option --live asks for the service of the provider.")]
    [InlineData(new[] { "question", "--live", "--port", "8113" }, "The options --replay and --port belong to the provider simulator, and the option --live asks for the service of the provider.")]
    [InlineData(new[] { "question", "--address", "http://localhost:11434/v1/" }, "The options --address and --key-variable belong to the service of a provider, which the option --live asks for.")]
    [InlineData(new[] { "question", "--key-variable", "OPENAI_API_KEY" }, "The options --address and --key-variable belong to the service of a provider, which the option --live asks for.")]
    [InlineData(new[] { "question", "--live" }, "A run against the service of a provider needs the model of the option --model.")]
    [InlineData(new[] { "question", "--live", "--address", "not an address", "--model", "m" }, "'not an address' is not the address of a service.")]
    [InlineData(new[] { "question", "--workflow", "--live", "--model", "m" }, workflowOptions)]
    [InlineData(new[] { "question", "--workflow", "--through-service" }, workflowOptions)]
    [InlineData(new[] { "question", "--workflow", "--replay", "recordings" }, workflowOptions)]
    [InlineData(new[] { "question", "--workflow", "--provider", "gapgpt" }, workflowOptions)]
    [InlineData(new[] { "question", "--workflow", "--port", "8113" }, workflowOptions)]
    public async Task Run_Should_SayWhatIsWrongWithItsOptions(string[] arguments, string expected)
    {
        WriteScenario("question", question);

        var actual = await RunAsync(["run", .. arguments, "--scenarios", Scenarios, "--output", Runs]);

        actual.Code.Should().Be(EvaluationCommandLine.Misused);
        actual.Error.ReplaceLineEndings("\n").Should().Be($"{expected}\n{hint}\n");
        Directory.Exists(Runs).Should().BeFalse("nothing ran");
    }

    [Theory]
    [InlineData(new[] { "answer" }, "The scenario 'answer' is not known. The scenarios are 'question'.")]
    [InlineData(new[] { "question", "--provider", "mistral" }, "The provider 'mistral' is not known. The providers are 'gapgpt', 'openai', 'openai-compatible', 'local', 'anthropic', 'google'.")]
    [InlineData(new[] { "question", "--live", "--provider", "mistral", "--model", "m" }, "The provider 'mistral' is not known. The providers are 'gapgpt', 'openai', 'openai-compatible', 'local', 'anthropic', 'google'.")]
    [InlineData(new[] { "question", "--live", "--provider", "mistral", "--model", "m", "--address", "https://api.mistral.example/v1" }, "The provider 'mistral' is not known. The providers are 'gapgpt', 'openai', 'openai-compatible', 'local', 'anthropic', 'google'.")]
    [InlineData(new[] { "question", "--timeout", "90000" }, "The wait for an answer is longer than zero and at most a day.")]
    [InlineData(new[] { "question", "--workflow" }, "These scenarios have no workflow: 'question'.")]
    [InlineData(new[] { "--all", "--workflow" }, "No scenario has a workflow.")]
    public async Task Run_Should_SayWhyItCannotStart(string[] arguments, string expected)
    {
        WriteScenario("question", question);

        var actual = await RunAsync(["run", .. arguments, "--scenarios", Scenarios, "--output", Runs]);

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.Trim().Should().Be(expected);
    }

    [Theory]
    [InlineData("MISSING_API_KEY")]
    [InlineData("SHORT_API_KEY")]
    [InlineData("SERVICE_ACCESS")]
    public async Task Run_Should_RefuseAKeyThatTheAgentWouldNotKeepToItself(string variable)
    {
        WriteScenario("question", question);

        // The agent treats the value of a variable as a secret when its name looks like the name of one and the value is long enough.
        var environment = EnvironmentOf(("SHORT_API_KEY", "sk-1"), ("SERVICE_ACCESS", "sk-live-0123456789"));

        var actual = await RunAsync(environment, "run", "question", "--live", "--model", "gpt-4o-mini", "--key-variable", variable, "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.Trim().Should().Be(
            $"The environment variable '{variable}' does not hold a key that the agent would keep to itself: it is not set, its value has fewer than 8 characters, "
            + "or its name does not contain a word such as KEY, TOKEN or SECRET.");
    }

    [Fact]
    public async Task List_Should_ShowTheScenarios()
    {
        WriteScenario("question", question);
        WriteScenario("fix", """{ "title": "A bug fix", "task": "Fix it.", "kind": "bug-fix", "checks": [ { "kind": "unchanged" } ] }""");
        WriteScenario("talk", """{ "title": "Two questions", "task": "What?", "followUps": [ "And why?" ], "checks": [ { "kind": "unchanged" } ] }""");

        var actual = await RunAsync("list", "--scenarios", "scenarios");

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded);
        actual.Output.ReplaceLineEndings("\n").Should().Be(
            "fix                    BugFix           A bug fix\n"
            + "question               Coding           An answer without a change\n"
            + "talk                   Conversation     Two questions\n"
            + $"3 scenario(s) in '{Scenarios}'.\n");
    }

    [Fact]
    public async Task List_Should_FindTheScenariosOfTheRepository_AboveTheCurrentDirectory()
    {
        Write("evaluation/scenarios/question/scenario.json", question);
        Directory.CreateDirectory(PathOf("evaluation", "scenarios", "question", "workspace"));
        Directory.CreateDirectory(PathOf("src", "App"));

        var environment = EnvironmentOf() with { CurrentDirectory = PathOf("src", "App") };

        var actual = await RunAsync(environment, "list");

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded);
        actual.Output.Should().Contain("question").And.Contain($"1 scenario(s) in '{PathOf("evaluation", "scenarios")}'.");
    }

    [Fact]
    public async Task List_Should_Fail_WhenAScenarioCannotRun()
    {
        WriteScenario("question", """{ "title": "An answer without a change" }""");

        var actual = await RunAsync("list", "--scenarios", Scenarios);

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.ReplaceLineEndings("\n").Should().Be(
            "The scenario 'question' has no task.\nThe scenario 'question' has no check. A scenario needs a check that does not rely on what the model says.\n");
    }

    [Fact]
    public async Task Report_Should_WriteTheReportOfTheRunsOfItsDirectories()
    {
        resultOf("add-feature", passed: true).Save(Write("first/add-feature/result.json", string.Empty));
        resultOf("fix-bug", passed: false).Save(Write("second/fix-bug/result.json", string.Empty));

        var shown = await RunAsync("report", "first", PathOf("second"));
        var written = await RunAsync("report", "first", "second", "--output", "reports/quality.md");

        shown.Code.Should().Be(EvaluationCommandLine.Succeeded);
        shown.Output.Should().StartWith("# Evaluation report\n\n2 run(s) of 2 scenario(s); 1 passed their checks.\n")
            .And.Contain("| add-feature | 2026-12-10 18:00 | recording (gapgpt, simulated-model) | text | passed | succeeded |")
            .And.Contain("- **fix-bug** (2026-12-10 18:00), tests: 2 of 9 test(s) failed.\n");
        written.Code.Should().Be(EvaluationCommandLine.Succeeded);
        written.Output.Trim().Should().Be($"The report of 2 run(s) was written to '{PathOf("reports", "quality.md")}'.");
        File.ReadAllText(PathOf("reports", "quality.md")).Should().Be(shown.Output);
    }

    [Fact]
    public async Task Report_Should_Fail_WhenItsDirectoriesHoldNoRun()
    {
        Directory.CreateDirectory(PathOf("empty"));

        var none = await RunAsync("report", "empty");
        var missing = await RunAsync("report", "nowhere");

        none.Code.Should().Be(EvaluationCommandLine.Failed);
        none.Error.Trim().Should().Be("No result of a run was found in 'empty'.");
        missing.Code.Should().Be(EvaluationCommandLine.Failed);
        missing.Error.Trim().Should().Be($"The directory '{PathOf("nowhere")}' does not exist.");
    }

    [Fact]
    public async Task Probe_Should_CompareAProviderWithItsService()
    {
        // The simulator stands in for the service here: it refuses a request without a key and answers a request with one.
        await using var service = await SimulatorHost.StartAsync(
            new() { Port = 0, DatabasePath = PathOf("service.db"), Replay = Recording.OfAnswers(SimulatedAnswer.Of("ok")) },
            Token);
        var address = service.UrlOf(ProviderProfile.GapGpt);
        var environment = EnvironmentOf(("GAPGPT_API_KEY", "sk-live-0123456789"));

        var refused = await RunAsync("probe", "gapgpt", "--address", address);
        var answered = await RunAsync(environment, "probe", "gapgpt", "--address", address.TrimEnd('/'), "--model", "gpt-test", "--key-variable", "GAPGPT_API_KEY", "--timeout", "30");

        refused.Code.Should().Be(EvaluationCommandLine.Succeeded);
        refused.Output.ReplaceLineEndings("\n").Should()
            .StartWith($"Provider 'gapgpt' at {address}\nRequest without a key: POST {address}chat/completions\n  Status 401, application/json: ")
            .And.EndWith("The service answers as the provider expects.\n");
        answered.Code.Should().Be(EvaluationCommandLine.Succeeded);
        answered.Output.Should().Contain($"Request with the key: POST {address}chat/completions").And.Contain("'ok', finish reason Stop, ").And.NotContain("sk-live");

        using var client = service.CreateClient();

        (await client.ExchangesAsync(service.Run, Token)).Should().ContainSingle().Which.Model.Should().Be("gpt-test");
    }

    [Fact]
    public async Task Probe_Should_ReportAnAddressThatIsNotTheAddressOfTheService()
    {
        await using var service = await SimulatorHost.StartAsync(new() { Port = 0, DatabasePath = PathOf("service.db") }, Token);

        var actual = await RunAsync("probe", "gapgpt", "--address", new Uri(service.Address, "elsewhere/v1/").ToString());

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed);
        actual.Output.Should().Contain("  Status 404, ").And.Contain("The service does not answer as the provider expects.");
    }

    [Fact]
    public async Task Probe_Should_RefuseAProviderThatItDoesNotKnow()
    {
        var actual = await RunAsync("probe", "mistral");

        actual.Code.Should().Be(EvaluationCommandLine.Failed);
        actual.Error.Should().StartWith("The provider 'mistral' is not known.");
    }

    [Fact]
    public async Task Program_Should_ReturnTheExitCodeOfTheCommand()
    {
        var actual = await Program.Main([]);

        actual.Should().Be(EvaluationCommandLine.Misused);
    }

    [Fact]
    public void Environment_Should_BeTheEnvironmentOfTheProcess()
    {
        var variable = $"MTPR_EVALUATION_TEST_{Guid.NewGuid():N}";

        Environment.SetEnvironmentVariable(variable, "a value");

        try
        {
            var actual = EvaluationEnvironment.OfProcess();

            actual.CurrentDirectory.Should().Be(Environment.CurrentDirectory);
            // The model reads the paths of a run, so the directory of the runs does not say that they belong to an evaluation.
            actual.DataDirectory.Should().EndWith(Path.Combine("MTPR.Agent", "Runs"));
            actual.Variables.Should().ContainKey(variable).WhoseValue.Should().Be("a value");
            actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    private static RunResult resultOf(string scenario, bool passed) =>
        new()
        {
            Scenario = scenario,
            Title = "A scenario",
            Run = scenario,
            StartedAt = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero),
            Model = new(ModelDescription.Recording, "gapgpt", "simulated-model"),
            Passed = passed,
            Checks = [new("tests", passed, passed ? "9 of 9 test(s) passed." : "2 of 9 test(s) failed.")],
        };
}
