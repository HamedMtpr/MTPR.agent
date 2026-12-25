using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.Evaluation.Tests;

/// <summary>
/// The command <c>run --live</c> leaves a recording of its model calls, so a run that a service was paid for can be replayed without it.
/// A simulator of the test stands in for the service: what it recorded itself is what the recording of the run has to hold.
/// </summary>
public sealed class LiveRecordingTests : EvaluationTest
{
    private const string talk = """
        {
          "title": "Questions about the notes",
          "task": "What is the motto of the project?",
          "followUps": [ "Since when?" ],
          "knowledge": false,
          "settings": { "permissions": { "mode": "readOnly", "rules": [] }, "retry": { "initialDelaySeconds": 0.01 } },
          "checks": [
            { "kind": "answer", "message": 1, "contains": [ "stay curious" ] },
            { "kind": "answer", "message": 2, "contains": [ "2019" ] }
          ]
        }
        """;

    private const string motto = "The motto of the project is 'stay curious'.";
    private const string year = "It has been the motto since 2019.";

    // A service gives every call of the native form an identifier of its own, which the result of the call names.
    private const string identifiedCalls = """
        I read both files.

        ```tool_call
        {"id":"call_00_kQ7","name":"read_file","arguments":{"path":"docs/notes.md"}}
        ```

        ```tool_call
        {"id":"call_01_kQ7","name":"read_file","arguments":{"path":"README.md"}}
        ```
        """;

    private static readonly string plainCalls = identifiedCalls
        .Replace("\"id\":\"call_00_kQ7\",", string.Empty, StringComparison.Ordinal)
        .Replace("\"id\":\"call_01_kQ7\",", string.Empty, StringComparison.Ordinal);

    public LiveRecordingTests()
    {
        Write("scenarios/settings.json", SharedSettings);
        WriteScenario(
            "talk",
            talk,
            ("README.md", "# Sample\n"),
            ("docs/notes.md", "# Notes\n\nThe motto is: stay curious. It has been the motto since 2019.\n"));
    }

    [Theory]
    [InlineData("gapgpt", "text", false)]
    [InlineData("gapgpt", "text", true)]
    [InlineData("openai", "native", false)]
    [InlineData("local", "native", true)]
    [InlineData("anthropic", "text", false)]
    [InlineData("anthropic", "native", false)]
    [InlineData("google", "text", false)]
    [InlineData("google", "native", false)]
    public async Task Run_Should_LeaveARecording_ThatReplaysEveryRequestAsItWas(string provider, string form, bool throughService)
    {
        SimulatedAnswer[] answers =
        [
            SimulatedAnswer.Of(form == "native" ? identifiedCalls : plainCalls),
            SimulatedAnswer.Of(motto),
            SimulatedAnswer.Of(year),
        ];

        // The run calls a service, which answers it with a script.
        var expected = await runWithServiceAsync(provider, form, Recording.OfAnswers(answers), options: Through(throughService));
        var file = PathOf("runs", "run-1", "recording.json");
        var recorded = Recording.Load(file);

        recorded.Run.Should().Be("run-1");
        recorded.Exchanges.Should().HaveCount(3);
        recorded.ToolCalls.Should().Be(form);
        File.ReadAllText(file).Should().Be((expected with { Run = "run-1" }).ToJson(), "the service recorded the same calls");

        // The same run against a service that has nothing but the recording, and that refuses every request which is not the recorded one.
        // The instructions name the directory of the run, so the second run gets the directory of the first one.
        Directory.Move(Runs, PathOf("recorded"));

        var replayed = await runWithServiceAsync(provider, form, recorded, strict: true, options: Through(throughService));

        replayed.Exchanges.Should().BeEquivalentTo(recorded.Exchanges, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Run_Should_RecordTheCallsThatFailed_BecauseTheRunGoesOnBehindThem()
    {
        var script = Recording.OfAnswers(
            SimulatedAnswer.Failing(FailureKind.Status, 429, retryAfterSeconds: 1),
            SimulatedAnswer.Failing(FailureKind.Unreadable),
            SimulatedAnswer.Failing(FailureKind.Disconnect),
            SimulatedAnswer.Of(motto),
            SimulatedAnswer.Of(year));

        var expected = await runWithServiceAsync("gapgpt", "text", script);

        ResultOf("run-1").Usage.Should().BeEquivalentTo(new { ModelCalls = 2, Retries = 3 });

        var recorded = Recording.Load(PathOf("runs", "run-1", "recording.json"));

        recorded.Exchanges.Select(exchange => exchange.Answer!.Failure).Take(3).Should().Equal(
            new SimulatedFailure { Kind = FailureKind.Status, Status = 429, RetryAfterSeconds = 1 },
            new SimulatedFailure { Kind = FailureKind.Unreadable },
            new SimulatedFailure { Kind = FailureKind.Disconnect });
        recorded.ToJson().Should().Be((expected with { Run = "run-1" }).ToJson());

        // The replay fails and recovers as the run did.
        recorded.Save(PathOf("recorded.json"));

        var replayed = await RunAsync("run", "talk", "--replay", "recorded.json", "--scenarios", Scenarios, "--output", PathOf("replays"));

        replayed.Code.Should().Be(EvaluationCommandLine.Succeeded, replayed.Output + replayed.Error);
        replayed.Output.Should().Contain("ModelRetried");
    }

    [Fact]
    public async Task Run_Should_StartARecordingOfItsOwn_WhenOneCommandRunsMoreThanOnce()
    {
        var script = Recording.OfAnswers(SimulatedAnswer.Of(motto), SimulatedAnswer.Of(year), SimulatedAnswer.Of(motto), SimulatedAnswer.Of(year));

        await runWithServiceAsync("local", "text", script, options: ["--repeat", "2"]);

        foreach (var run in new[] { "run-1", "run-2" })
        {
            var recorded = Recording.Load(PathOf("runs", run, "recording.json"));

            recorded.Run.Should().Be(run);
            recorded.Exchanges.Select(exchange => (exchange.Extends, exchange.Answer!.Text)).Should().Equal((null, motto), (1, year));
        }
    }

    [Fact]
    public async Task Run_Should_LeaveARecording_WhenTheServiceRefusesTheKey()
    {
        var refusal = Recording.OfAnswers(SimulatedAnswer.Failing(FailureKind.Status, 401));

        var expected = await runWithServiceAsync("openai", "text", refusal, code: EvaluationCommandLine.NotPassed);

        var result = ResultOf("run-1");

        result.Status.Should().Be(AgentStatus.Failed);
        result.Checks[0].Details.Should().StartWith("The run of message 1 of 2 ended as Failed: Language model call failed: OpenAI request failed with status 401");
        Recording.Load(PathOf("runs", "run-1", "recording.json")).ToJson().Should().Be((expected with { Run = "run-1" }).ToJson());
    }

    /// <summary>
    /// Runs the scenario of the tests against a service, and stops the service.
    /// </summary>
    /// <param name="provider">The provider that calls the service.</param>
    /// <param name="form">The form of the tool calls.</param>
    /// <param name="answers">What the service answers.</param>
    /// <param name="strict">Whether the service refuses a request that departs from the recording.</param>
    /// <param name="code">The exit code that the command has to return.</param>
    /// <param name="options">Further options of the command.</param>
    /// <returns>What the service recorded.</returns>
    private async Task<Recording> runWithServiceAsync(
        string provider,
        string form,
        Recording answers,
        bool strict = false,
        int code = EvaluationCommandLine.Succeeded,
        params string[] options)
    {
        const string key = "sk-live-0123456789";
        var profile = ProviderProfile.All.Single(candidate => candidate.Name == provider);
        var settings = Write("form.json", $$"""{ "toolCalls": "{{form}}" }""");

        await using var service = await SimulatorHost.StartAsync(
            new() { Port = 0, DatabasePath = PathOf(Guid.NewGuid().ToString("N"), "service.db"), Replay = answers, Strict = strict },
            Token);

        var actual = await RunAsync(
            EnvironmentOf(("SERVICE_API_KEY", key)),
            [
                "run", "talk", "--scenarios", Scenarios, "--output", Runs, "--settings", settings,
                "--live", "--provider", provider, "--address", service.UrlOf(profile), "--model", "live-model", "--key-variable", "SERVICE_API_KEY",
                .. options,
            ]);

        actual.Code.Should().Be(code, actual.Output + actual.Error);

        foreach (var recording in Directory.GetFiles(Runs, "recording.json", SearchOption.AllDirectories))
        {
            File.ReadAllText(recording).Should().NotContain(key, "the key belongs to the headers, and a recording holds messages and answers");
        }

        using var client = service.CreateClient();

        return await client.ExportAsync(service.Run, Token);
    }
}
