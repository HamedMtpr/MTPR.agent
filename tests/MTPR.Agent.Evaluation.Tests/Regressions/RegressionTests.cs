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

    private static string recordingOf(string name) => Path.GetFullPath(Path.Combine(scenarios, "..", "regressions", name + ".json"));
}
