using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// The agent runs a task with the simulator behind its provider. A responder answers its model calls, the run is recorded,
/// and the recording replays the run to the same outcome.
/// </summary>
public sealed class AgentRunTests : AgentSimulatorTest
{
    // The provider is busy once in the middle of the run, so the recording holds a failure and the retry of the agent.
    private static readonly SimulatedAnswer[] answers =
    [
        SimulatedAnswer.Of(ListFiles),
        SimulatedAnswer.Failing(FailureKind.Status, 503),
        SimulatedAnswer.Of(ReadNotes),
        SimulatedAnswer.Of(Complete),
        SimulatedAnswer.Of(FinalAnswer),
    ];

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Agent_Should_CompleteATask_WithAResponderBehindItsProvider(string provider)
    {
        await CreateWorkspaceAsync();

        var simulator = await StartAsync(Options with { RunName = "tour" });
        var client = ClientOf(simulator);
        var runner = CreateRunner(ModelOf(simulator, ProfileOf(provider)));

        var responder = respondAsync(client);
        var actual = await runner.RunAsync(new AgentTask(Task), Token);
        var seen = await responder;

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be(FinalAnswer);

        // The responder read the task first, and then only what every step added: its own answer and the result of the tool.
        seen[0].Extends.Should().BeNull();
        seen[0].Added.Select(message => message.Role).Should().Equal(ConversationMessage.System, ConversationMessage.User);
        seen[0].Added[0].Text.Should().Contain("list_directory").And.Contain("complete_task");
        seen[0].Added[1].Text.Should().Be(Task);
        seen[1].Extends.Should().Be(1);
        seen[1].Added.Select(message => message.Role).Should().Equal(ConversationMessage.Assistant, ConversationMessage.User);
        seen[1].Added[0].Text.Should().Be(ListFiles);
        seen[1].Added[1].Text.Should().Contain("README.md").And.Contain("docs/");

        // After the failure the agent sent the same request again.
        seen[2].Extends.Should().Be(2);
        seen[2].Added.Should().BeEmpty();
        seen[3].Added[1].Text.Should().Contain("The greeter greets by name.");
        seen[4].Added[1].Text.Should().Contain("All completion criteria are met");
        seen.Select(exchange => exchange.Provider).Should().AllBe(provider);
        seen.Select(exchange => exchange.Model).Should().AllBe("simulated-model");

        // The usage that the simulator reported is the usage of the report of the run: the failed call counts as a retry and not as a call.
        var exchanges = await client.ExchangesAsync("tour", Token);
        var answered = exchanges.Where(exchange => exchange.Answer!.Failure is null).ToList();
        var report = actual.Report!;

        exchanges.Should().HaveCount(5);
        report.ModelCalls.Should().Be(4);
        report.ModelRetries.Should().Be(1);
        report.TokensAreEstimated.Should().BeFalse();
        report.PromptTokens.Should().Be(answered.Sum(exchange => exchange.PromptTokens));
        report.CompletionTokens.Should().Be(answered.Sum(exchange => exchange.CompletionTokens));
        report.ToolCalls.Should().Be(3);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Agent_Should_CompleteATask_InTheNativeFormOfItsProvider(string provider)
    {
        await CreateWorkspaceAsync();

        var simulator = await StartAsync(Options with { RunName = "native" });
        var client = ClientOf(simulator);
        var runner = CreateRunner(ModelOf(simulator, ProfileOf(provider)), ToolCallForm.Native);

        // The responder answers in the text form as ever; the simulator delivers the blocks of its answers as calls of the protocol.
        var responder = respondAsync(client, [SimulatedAnswer.Of(ListFiles), SimulatedAnswer.Of(ReadNotes), SimulatedAnswer.Of(Complete), SimulatedAnswer.Of(FinalAnswer)]);
        var actual = await runner.RunAsync(new AgentTask(Task), Token);
        var seen = await responder;

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be(FinalAnswer);
        actual.Report!.ToolCalls.Should().Be(3);

        // The instructions leave the protocol of the text form out, and the request offers the tools in the form of the protocol.
        seen[0].Added[0].Text.Should().NotContain("```tool_call").And.Contain("tool calling of the conversation");
        OfferedTool.From(seen[0].Parameters).Select(tool => tool.Name).Should().Contain(["list_directory", "read_file", "complete_task"]);

        // The responder reads the call of the model and its result in the text form, bound by the identifier that the simulator gave the call.
        seen[1].Added.Select(message => message.Role).Should().Equal(ConversationMessage.Assistant, ConversationMessage.Tool);
        seen[1].Added[0].Text.Should().Contain("\"id\":\"call_1_1\"").And.Contain("\"name\":\"list_directory\"");
        seen[1].Added[1].Text.Should().StartWith("<tool_result").And.Contain("Succeeded").And.Contain("README.md");
        seen[3].Added[1].Text.Should().Contain("All completion criteria are met");
    }

    [Fact]
    public async Task RecordedRun_Should_ReplayToTheSameOutcome_AfterItsExportAsTextAndItsImport()
    {
        await CreateWorkspaceAsync();

        var file = PathOf("tour.json");
        AgentResult recorded;

        await using (var live = await SimulatorHost.StartAsync(Options with { RunName = "tour" }, Token))
        {
            using var client = live.CreateClient();
            var responder = respondAsync(client);

            recorded = await CreateRunner(ModelOf(live, ProviderProfile.OpenAi)).RunAsync(new AgentTask(Task), Token);
            await responder;
            (await client.ExportAsync("tour", Token)).Save(file);
        }

        // The recording is text: one line of a conversation is one line of the file, and a request is written as what it adds.
        var text = await File.ReadAllTextAsync(file, Token);

        text.Should().StartWith("{\n  \"format\": \"mtpr-provider-simulator-recording\",\n  \"version\": 1,\n  \"run\": \"tour\",");
        text.Should().Contain("\"extends\": 2,\n      \"added\": [],").And.Contain("\"kind\": \"status\",\n          \"status\": 503");
        text.Split("You are a coding agent").Should().HaveCount(2, "the instructions of the run are written once");

        // Another simulator with another database reads the file and answers from it. A request that is not the recorded one would be refused.
        var replaying = await StartAsync(Options with { DatabasePath = PathOf("replay.db"), RunName = "tour-again", Replay = Recording.Load(file), Strict = true });
        var replayed = await CreateRunner(ModelOf(replaying, ProviderProfile.OpenAi)).RunAsync(new AgentTask(Task), Token);
        var replayClient = ClientOf(replaying);

        replayed.Status.Should().Be(recorded.Status, replayed.Summary);
        replayed.Summary.Should().Be(recorded.Summary);
        replayed.Iterations.Should().Be(recorded.Iterations);
        usageOf(replayed).Should().Be(usageOf(recorded));

        var runs = await replayClient.RunsAsync(Token);

        runs.Select(run => (run.Name, run.Source, run.Replays, run.Strict, run.Exchanges, run.Departures, run.Current)).Should().Equal(
            ("tour", AnswerSources.Recording, null, false, 5, 0, false),
            ("tour-again", AnswerSources.Replay, "tour", true, 5, 0, true));

        var original = await replayClient.ExchangesAsync("tour", Token);
        var again = await replayClient.ExchangesAsync("tour-again", Token);

        again.Select(exchange => exchange.ConversationHash).Should().Equal(original.Select(exchange => exchange.ConversationHash));
        again.Select(exchange => exchange.Answer).Should().Equal(original.Select(exchange => exchange.Answer));
        again.Select(exchange => exchange.AnsweredBy).Should().AllBe(AnswerSources.Replay);
        again.Should().OnlyContain(exchange => exchange.Note == null && !exchange.Departed);

        // The run that replayed the recording is written as the same recording again.
        (await replayClient.ExportAsync("tour-again", Token) with { Run = "tour" }).ToJson().Should().Be(text);
    }

    [Fact]
    public async Task NativeRun_Should_BeRecordedInItsForm_When_ItEndsBeforeTheFirstResultOfACall()
    {
        await CreateWorkspaceAsync();

        var simulator = await StartAsync(Options with { RunName = "at-once" });
        var client = ClientOf(simulator);
        var runner = CreateRunner(ModelOf(simulator, ProviderProfile.OpenAi), ToolCallForm.Native);

        // The model answers at once, so no result of a call goes back: only the request says that the run spoke the native form.
        var responder = respondAsync(client, [SimulatedAnswer.Of(FinalAnswer)]);
        var actual = await runner.RunAsync(new AgentTask(Task), Token);
        await responder;

        var recording = await client.ExportAsync("at-once", Token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        recording.Exchanges.Should().ContainSingle().Which.OfferedTools.Should().BeTrue();
        recording.ToolCalls.Should().Be("native");
        recording.ToJson().Should().Contain("\"offeredTools\": true");

        // A recording that is imported is written again in its form.
        var imported = await client.ImportAsync(recording, "at-once-imported", Token);
        var again = await client.ExportAsync(imported.Name, Token);

        again.Exchanges.Should().ContainSingle().Which.OfferedTools.Should().BeTrue();
        again.ToolCalls.Should().Be("native");
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task RecordedRun_Should_ReplayThroughEveryProvider(string provider)
    {
        await CreateWorkspaceAsync();

        Recording recording;

        await using (var live = await SimulatorHost.StartAsync(Options with { RunName = "tour" }, Token))
        {
            using var client = live.CreateClient();
            var responder = respondAsync(client);

            await CreateRunner(ModelOf(live, ProviderProfile.GapGpt)).RunAsync(new AgentTask(Task), Token);
            await responder;
            recording = await client.ExportAsync("tour", Token);
        }

        // Every protocol carries the same conversation, so the run that was recorded through one provider is the recorded one through another.
        var replaying = await StartAsync(Options with { DatabasePath = PathOf("replay.db"), Replay = recording, Strict = true });
        var actual = await CreateRunner(ModelOf(replaying, ProfileOf(provider))).RunAsync(new AgentTask(Task), Token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be(FinalAnswer);
        actual.Report!.ModelRetries.Should().Be(1);
        (await ClientOf(replaying).RunsAsync(Token))[^1].Should().BeEquivalentTo(new { Exchanges = 5, Departures = 0, Replays = "tour" });
    }

    /// <returns>What a run used, without the durations, which no two runs share.</returns>
    private static string usageOf(AgentResult result)
    {
        var report = result.Report!;
        var tools = string.Join(", ", report.Tools.Select(tool => $"{tool.Tool} {tool.Calls}/{tool.Failures}"));

        return $"{report.ModelCalls} calls, {report.ModelRetries} retries, {report.PromptTokens} + {report.CompletionTokens} tokens, estimated: {report.TokensAreEstimated}, tools: {tools}";
    }

    private static async Task<List<Exchange>> respondAsync(SimulatorClient client, SimulatedAnswer[]? given = null)
    {
        List<Exchange> seen = [];

        foreach (var answer in given ?? answers)
        {
            seen.Add(await AnswerNextAsync(client, answer));
        }

        return seen;
    }
}
