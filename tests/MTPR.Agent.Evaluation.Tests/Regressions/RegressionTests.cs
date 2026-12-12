using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Tests.Scenarios;

namespace MTPR.Agent.Evaluation.Tests.Regressions;

/// <summary>
/// The defects that a run with a real model, a real service or the simulator showed, each with the recording that shows it.
/// A test replays the recording and expects what the agent does since the defect was fixed.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class RegressionTests : ScenarioReplayTest
{
    [Fact]
    public async Task RefusedKey_Should_BeReportedInTheWordsOfTheService()
    {
        // The verification of the first provider showed it: the service says why it refuses a key, and the agent reported the status alone.
        var actual = await RunAsync("run", "answer-question", "--replay", RegressionOf("refused-key"), "--scenarios", RepositoryScenarios, "--output", Runs);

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
            "run", "answer-question", "--provider", "google", "--replay", RegressionOf("busy-google"), "--scenarios", RepositoryScenarios, "--output", Runs);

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

        var actual = await RunAsync("run", "notes", "--replay", RegressionOf("line-ends"), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var requests = ExchangesOf("notes");

        requests.SelectMany(request => request.Added).Should().OnlyContain(message => !message.Text.Contains('\r'));
        requests[1].Added[1].Text.Should().Contain("first\nsecond\nthird\n");

        // The file itself keeps its line ends: the agent changed nothing.
        File.ReadAllText(PathOf("runs", "notes", "workspace", "docs", "notes.txt")).Should().Be("first\r\nsecond\r\nthird\r\n");
    }

    [Fact]
    public async Task CommandOutput_Should_ReachTheModelAsItWasWritten()
    {
        // The validation with a blind responder showed it: a test of the model compared a text with a letter outside of ASCII, and the output
        // of the test run reached the model with other characters in place of that letter and of the arrows of the comparison.
        // The agent read the output of a command with the code page of the console of its host. A command inside the process of a test
        // has no such console, so this test starts the program as the validation did.
        const string notes = "Zo\u00eb\n\u0130stanbul\n\u2193 down, \u0633\u0644\u0627\u0645\n";

        WriteScenario(
            "names",
            """
            {
              "title": "A file with letters outside of ASCII",
              "task": "Who wrote the lines of the notes?",
              "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
              "checks": [ { "kind": "unchanged" } ]
            }
            """,
            ("docs/names.txt", notes));

        var actual = await RunProgramAsync("run", "names", "--replay", RegressionOf("command-output"), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        // Git writes the lines of the file behind the commit of each of them, and the model reads them as the file holds them.
        var blame = ExchangesOf("names")[1].Added[1].Text;

        blame.Should().Contain(") Zo\u00eb\n").And.Contain(") \u0130stanbul\n").And.Contain(") \u2193 down, \u0633\u0644\u0627\u0645\n");
    }

    [Fact]
    public async Task Search_Should_LeaveOutWhatABuildWrote()
    {
        // The validation with a blind responder showed it: the model searched for the rates after the tests of the baseline had built
        // the repository, and twenty-five of the thirty-two hits were generated files of the build output.
        WriteScenario(
            "rates",
            """
            {
              "title": "A repository that was built",
              "task": "Where are the tax rates?",
              "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
              "checks": [ { "kind": "unchanged" } ]
            }
            """,
            ("src/Billing/Invoice.cs", "decimal rate = 0.19m;\n"),
            ("src/Billing/obj/Debug/net10.0/Billing.AssemblyInfo.cs", "// This code was generated by a tool.\n"),
            ("src/Billing/obj/project.assets.json", "{ \"generated\": true }\n"),
            ("src/Billing/bin/Debug/net10.0/Billing.deps.json", "{ \"generated\": true }\n"),
            ("tests/Billing.Tests/InvoiceTests.cs", "// Total_Should_Fail_ForACountryWithoutARate\n"));

        var actual = await RunAsync("run", "rates", "--replay", RegressionOf("search-in-build-output"), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);
        ExchangesOf("rates")[1].Added[1].Text.Should().Be(
            "<tool_result id=\"call-1-1\" status=\"Succeeded\">\n"
            + "src/Billing/Invoice.cs:1: decimal rate = 0.19m;\n"
            + "tests/Billing.Tests/InvoiceTests.cs:1: // Total_Should_Fail_ForACountryWithoutARate\n"
            + "</tool_result>");
    }

    [Fact]
    public async Task ToolCall_Should_NotBeTakenForAnAnswer_WhenItComesInTheFormOfAnotherProtocol()
    {
        // The second blind round showed it: a model wrote its calls in the markup of its own tool protocol. The agent took such a reply
        // for a final answer and answered with what the task still lacked. A run that only reads lacks nothing, so there the markup
        // would have been accepted as the answer. The recording starts with the reply of that run.
        WriteScenario(
            "motto",
            """
            {
              "title": "A question about a file",
              "task": "What is the motto of the project?",
              "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
              "checks": [ { "kind": "answer", "contains": [ "stay curious" ] } ]
            }
            """,
            ("docs/notes.md", "# Notes\n\nThe motto is: stay curious.\n"));

        var actual = await RunAsync("run", "motto", "--replay", RegressionOf("foreign-tool-call"), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        // The model is told that nothing was executed and how a tool is called. Its next reply is a call that the agent reads.
        ExchangesOf("motto")[1].Added[1].Text.Should().Be(
            "<tool_error>The reply holds the tool 'list_directory' in another form than a tool call, which cannot be read as a tool call, "
            + "so nothing was executed. To call a tool, write a fenced block named tool_call that contains a JSON object with the tool \"name\" "
            + "and its \"arguments\". A final answer holds no call of a tool.</tool_error>");
        ResultOf("motto").Usage.Should().BeEquivalentTo(new { Iterations = 3, ToolCalls = 1, UnreadableToolCalls = 1, RejectedAnswers = 0 });
    }

    [Fact]
    public async Task Tools_Should_SayWhatIsWrongWithACall_InTheWordsOfTheWorkspace()
    {
        // The second blind round showed it: a model brought the name of a tool from another program, asked the search for the lines
        // of one file, and read a directory as a file. It was told that the tool is unknown, that a directory was not found, and that
        // the access is denied, the last two with the full path of the workspace. The recording holds these calls.
        WriteScenario(
            "motto",
            """
            {
              "title": "A question about a file",
              "task": "What is the motto of the project?",
              "settings": { "permissions": { "mode": "readOnly", "rules": [] } },
              "checks": [ { "kind": "answer", "contains": [ "stay curious" ] } ]
            }
            """,
            ("docs/notes.md", "# Notes\n\nThe motto is: stay curious.\n"));

        var actual = await RunAsync("run", "motto", "--replay", RegressionOf("tool-mistakes"), "--scenarios", Scenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var results = ExchangesOf("motto")[1].Added[1].Text;

        results.Should()
            .Contain("<tool_result id=\"call-1-1\" status=\"Failed\">\nUnknown tool 'read'. The tools are: list_directory, read_file, search_files, ")
            .And.Contain("<tool_result id=\"call-1-2\" status=\"Succeeded\">\ndocs/notes.md:3: The motto is: stay curious.\n</tool_result>")
            .And.Contain("<tool_result id=\"call-1-3\" status=\"Failed\">\n'docs' is a directory. Use list_directory to see what it holds.\n</tool_result>")
            .And.Contain("<tool_result id=\"call-1-4\" status=\"Failed\">\n'docs/notes.md' is a file. Use read_file to read it.\n</tool_result>")
            .And.Contain("<tool_result id=\"call-1-5\" status=\"Failed\">\nThe path 'notes' does not exist.\n</tool_result>");

        // What is wrong with a path is said with the path as the model wrote it, not with the place of the workspace on the machine.
        results.Should().NotContain(Root).And.NotContain("workspace");
    }

    [Fact]
    public async Task ReadOnlyRun_Should_BeToldThatItEndsWithAnAnswer()
    {
        // A run with a real model showed it: an agent that only reads got the coding workflow as its instructions, so the model built,
        // tested and reviewed, and the permissions refused these calls. The recording holds the answers of that run.
        var actual = await RunAsync("run", "answer-question", "--replay", RegressionOf("read-only-workflow"), "--scenarios", RepositoryScenarios, "--output", Runs);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var instructions = ExchangesOf("answer-question")[0].Added[0].Text;

        instructions.Should().Contain("Read-only workflow.").And.Contain("2. Give the final answer from what you found.");
        instructions.Should().NotContain("Coding workflow").And.NotContain("4. Build with build_project");
    }
}
