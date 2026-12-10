using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.Evaluation.Tests.Regressions;

/// <summary>
/// The defects that a run with a real model, a real service or the simulator showed, each with the recording that shows it.
/// A test replays the recording and expects what the agent does since the defect was fixed.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class RegressionTests : EvaluationTest
{
    private static readonly string scenarios = ScenarioCatalog.Locate(null, AppContext.BaseDirectory);

    [Fact]
    public async Task RefusedKey_Should_BeReportedInTheWordsOfTheService()
    {
        // The verification of the first provider showed it: the service says why it refuses a key, and the agent reported the status alone.
        var actual = await RunAsync("run", "answer-question", "--replay", recordingOf("refused-key"), "--scenarios", scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);

        var result = ResultOf("answer-question");

        result.Status.Should().Be(AgentStatus.Failed);
        result.Summary.Should().Be(
            "Language model call failed: GapGPT request failed with status 401: This API key does not exist or was deleted. "
            + "Check the key you are sending, or create a new one");
        result.Usage.Retries.Should().Be(0, "a refused key is not tried again");
    }

    [Fact]
    public async Task BusyGoogle_Should_BeAskedAgainAfterTheWaitThatItNames()
    {
        // M13 showed it: Gemini names the wait of a busy service in the body of its error, and the provider read a header only.
        // The host is patient for ten seconds and would wait for ten milliseconds by itself; the service asks for two seconds.
        var environment = EnvironmentOf(("MTPR_AGENT_RETRY__INITIALDELAYSECONDS", "0.01"), ("MTPR_AGENT_RETRY__MAXDELAYSECONDS", "10"));

        var actual = await RunAsync(
            environment,
            "run", "answer-question", "--provider", "google", "--replay", recordingOf("busy-google"), "--scenarios", scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        JsonLinesOf(PathOf("runs", "answer-question", "events.jsonl"))
            .Where(entry => entry.GetProperty("kind").GetString() == "model-retried")
            .Select(entry => entry.GetProperty("message").GetString())
            .Should().ContainSingle()
            .Which.Should().StartWith("Attempt 1 of the model call failed: Google request failed with status 429: Resource has been exhausted")
            .And.EndWith("The call is tried again in 2 seconds.");
        ResultOf("answer-question").Usage.Retries.Should().Be(1);
    }

    [Fact]
    public async Task Conversation_Should_ReachTheModelWithLineFeeds_OnEverySystem()
    {
        // M13 showed it: the agent built its messages with the line ends of the system that it ran on, so a model on Windows read
        // instructions with two kinds of line ends, and a file of Windows reached it with carriage returns on every system.
        WriteScenario(
            "notes",
            """
            {
              "title": "A file with the line ends of Windows",
              "task": "How many lines do the notes have?",
              "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
              "checks": [ { "kind": "unchanged" } ]
            }
            """,
            ("docs/notes.txt", "first\r\nsecond\r\nthird\r\n"));

        var actual = await RunAsync("run", "notes", "--replay", recordingOf("line-ends"), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var requests = Recording.Load(PathOf("runs", "notes", "recording.json")).Exchanges;

        requests.SelectMany(request => request.Added).Should().OnlyContain(message => !message.Text.Contains('\r'));
        requests[1].Added[1].Text.Should().Contain("first\nsecond\nthird\n");

        // The file itself keeps its line ends: the agent changed nothing.
        File.ReadAllText(PathOf("runs", "notes", "workspace", "docs", "notes.txt")).Should().Be("first\r\nsecond\r\nthird\r\n");
    }

    [Fact]
    public async Task ReadOnlyRun_Should_BeToldThatItEndsWithAnAnswer()
    {
        // A run with a real model showed it: an agent that only reads got the coding workflow as its instructions, so the model built,
        // tested and reviewed, and the permissions refused these calls. The recording holds the answers of that run.
        var actual = await RunAsync("run", "answer-question", "--replay", recordingOf("read-only-workflow"), "--scenarios", scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var instructions = Recording.Load(PathOf("runs", "answer-question", "recording.json")).Exchanges[0].Added[0].Text;

        instructions.Should().Contain("Read-only workflow.").And.Contain("2. Give the final answer from what you found.");
        instructions.Should().NotContain("Coding workflow").And.NotContain("4. Build with build_project");
    }

    private static string recordingOf(string name) => Path.GetFullPath(Path.Combine(scenarios, "..", "regressions", name + ".json"));
}
