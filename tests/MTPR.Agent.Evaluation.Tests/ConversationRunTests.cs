using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.Evaluation.Tests;

/// <summary>
/// The command <c>run</c> with a scenario whose user sends more than one message, as a user of the chat does. The scenarios of these tests
/// need no compiler.
/// </summary>
public sealed class ConversationRunTests : EvaluationTest
{
    private const string talk = """
        {
          "title": "Questions about the notes",
          "task": "What is the motto of the project?",
          "followUps": [ "Since when?", "Who says so?" ],
          "knowledge": false,
          "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
          "checks": [
            { "kind": "unchanged", "name": "nothing was changed" },
            { "kind": "answer", "name": "the motto", "message": 1, "contains": [ "stay curious" ] },
            { "kind": "answer", "name": "the year", "message": 2, "contains": [ "2019" ] },
            { "kind": "answer", "name": "the source", "contains": [ "docs/notes.md" ] }
          ]
        }
        """;

    private const string readNotes = """{"path":"docs/notes.md"}""";
    private const string motto = "The motto of the project is 'stay curious'.";
    private const string year = "It has been the motto since 2019.";
    private const string source = "The file docs/notes.md says so.";

    private static readonly (string Path, string Content)[] workspace =
    [
        ("README.md", "# Sample\n"),
        ("docs/notes.md", "# Notes\n\nThe motto is: stay curious. It has been the motto since 2019.\n"),
    ];

    public ConversationRunTests()
    {
        Write("scenarios/settings.json", SharedSettings);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_Should_SendTheMessagesOfAConversation_OneAfterTheOther_AndCheckTheirAnswers(bool throughService)
    {
        WriteScenario("talk", talk, workspace);

        var script = WriteScript("talk", ToolCall("read_file", readNotes), motto, year, source);

        var actual = await RunAsync(["run", "talk", "--replay", script, "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        actual.Error.Should().BeEmpty();
        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output);
        linesOf(actual).Should().ContainInOrder(
            "[talk] The user sends message 1 of 3.",
            "[talk]   0 RunStarted: What is the motto of the project?",
            $"[talk]   2 RunCompleted: Succeeded: {motto}",
            "[talk] The user sends message 2 of 3.",
            "[talk]   0 RunStarted: Since when?",
            $"[talk]   1 RunCompleted: Succeeded: {year}",
            "[talk] The user sends message 3 of 3.",
            "[talk]   0 RunStarted: Who says so?",
            $"[talk]   1 RunCompleted: Succeeded: {source}",
            "[talk] check 'completion' passed: The agent answered all 3 messages.",
            "[talk] check 'nothing was changed' passed: Nothing differs from the commit from before the run.",
            "[talk] check 'the motto' passed: The answer to message 1 names what the check expects.",
            "[talk] check 'the year' passed: The answer to message 2 names what the check expects.",
            "[talk] check 'the source' passed: The answer names what the check expects.",
            "[talk] PASSED: Succeeded after 4 iteration(s), 4 model call(s) and 1 tool call(s).");

        // The runs of all messages are one run of the scenario: its usage is the one of the whole conversation, and its summary the last answer.
        var result = ResultOf("talk");

        result.Should().BeEquivalentTo(new { Passed = true, Status = AgentStatus.Succeeded, Summary = source, Continued = false });
        result.Usage.Should().BeEquivalentTo(new { Iterations = 4, ModelCalls = 4, ToolCalls = 1, VerificationRounds = 0 });
        File.ReadAllText(PathOf("runs", "report.md")).Should().Contain("| passed | succeeded | 4 | 4 |");

        // The model read the file once. Every message went on with what was said before it, so no question named what it is about again.
        var exchanges = Recording.Load(PathOf("runs", "talk", "recording.json")).Exchanges;

        exchanges.Select(exchange => exchange.Extends).Should().Equal(null, 1, 2, 3);
        exchanges[1].Added.Select(message => message.Role).Should().Equal(ConversationMessage.Assistant, ConversationMessage.User);
        exchanges[2].Added.Should().Equal(new ConversationMessage(ConversationMessage.Assistant, motto), new ConversationMessage(ConversationMessage.User, "Since when?"));
        exchanges[3].Added.Should().Equal(new ConversationMessage(ConversationMessage.Assistant, year), new ConversationMessage(ConversationMessage.User, "Who says so?"));

        // Every message is a run of the agent with an audit log of its own. The facts of the run of the scenario come from all of them.
        Directory.GetFiles(PathOf("runs", "talk", "audit"), "audit-*.jsonl").Should().HaveCount(3);
        JsonLinesOf(PathOf("runs", "talk", "events.jsonl")).Count(entry => entry.GetProperty("kind").GetString() == "run-completed").Should().Be(3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_Should_EndAConversation_WithTheFirstMessageThatGotNoAnswer(bool throughService)
    {
        WriteScenario("talk", talk, workspace);

        // The recording ends after the first answer, so the service has none for the second message. The third message would build on it.
        const string ended = "The run of message 2 of 3 ended as Failed: Language model call failed: GapGPT request failed with status 400: "
            + "The recording 'talk.recorded' holds 2 exchange(s), and this is request 3 of the run.";

        var script = WriteScript("talk", ToolCall("read_file", readNotes), motto);

        var actual = await RunAsync(["run", "talk", "--replay", script, "--scenarios", Scenarios, "--output", Runs, .. Through(throughService)]);

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);
        actual.Output.Should().Contain("The user sends message 2 of 3.").And.NotContain("The user sends message 3 of 3.");

        var result = ResultOf("talk");

        result.Status.Should().Be(AgentStatus.Failed);
        result.Checks.Take(5).Should().Equal(
            new CheckOutcome("completion", false, ended),
            new CheckOutcome("nothing was changed", true, "Nothing differs from the commit from before the run."),
            new CheckOutcome("the motto", true, "The answer to message 1 names what the check expects."),
            new CheckOutcome("the year", false, "Message 2 got no answer."),
            new CheckOutcome("the source", false, "The run gave no final answer."));
        result.Usage.ModelCalls.Should().Be(2, "a call that failed is no model call of the run");
    }

    [Fact]
    public async Task Run_Should_LetAResponderTellTheMessagesOfAConversationApart()
    {
        WriteScenario("talk", talk.Replace(", \"Who says so?\"", string.Empty, StringComparison.Ordinal), workspace);

        var command = RunAsync("run", "talk", "--scenarios", Scenarios, "--output", Runs, "--timeout", "120");
        using SimulatorClient responder = new(await AddressOfSimulatorAsync());
        List<string> read = [];

        foreach (var answer in new[] { motto, $"{year} The file docs/notes.md says so." })
        {
            var request = await responder.NextAsync(TimeSpan.FromSeconds(60), Token);

            read.Add(request!.Messages![^1].Text);
            await responder.AnswerAsync(request.Id, SimulatedAnswer.Of(answer), Token);
        }

        var actual = await command;

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        read.Should().Equal("What is the motto of the project?", "Since when?");
    }

    private static string[] linesOf(CommandOutcome outcome) =>
        outcome.Output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
