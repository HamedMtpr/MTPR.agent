using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// A run is recorded, moved in and out of the store as text, and replayed. A replay tells a request that is not the recorded one.
/// </summary>
public sealed class ReplayTests : SimulatorTest
{
    private static readonly LanguageModelRequest first = RequestOf("gpt-4o", (ChatRole.System, "You are an agent."), (ChatRole.User, "List the files."));

    private static readonly LanguageModelRequest second = first with
    {
        Messages = [.. first.Messages, new(ChatRole.Assistant, "list_directory"), new(ChatRole.User, "a.txt")],
    };

    private static readonly Recording recording = new()
    {
        Run = "recorded",
        Exchanges =
        [
            new() { Provider = "openai", Model = "gpt-4o", Added = [SystemMessage("You are an agent."), UserMessage("List the files.")], Answer = SimulatedAnswer.Of("list_directory") },
            new() { Provider = "openai", Model = "gpt-4o", Extends = 1, Added = [AssistantMessage("list_directory"), UserMessage("a.txt")], Answer = SimulatedAnswer.Of("One file.") },
        ],
    };

    [Fact]
    public async Task Script_Should_AnswerTheRequestsInItsOrder_WhateverTheyAsk()
    {
        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of("one"), SimulatedAnswer.Of("two")), Strict = true });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProviderProfile.OpenAi);

        (await model.CompleteAsync(second, Token)).Content.Should().Be("one");
        (await model.CompleteAsync(first, Token)).Content.Should().Be("two");

        var runs = await client.RunsAsync(Token);

        runs.Select(run => (run.Name, run.Source, run.Exchanges, run.Departures)).Should().Equal(
            ("recording", AnswerSources.Recording, 2, 0),
            (simulator.Run, AnswerSources.Replay, 2, 0));
        (await client.ExchangesAsync(simulator.Run, Token)).Select(exchange => exchange.AnsweredBy).Should().AllBe(AnswerSources.Replay);
    }

    [Fact]
    public async Task Replay_Should_RefuseARequestBeyondTheEndOfTheRecording()
    {
        var simulator = await StartAsync(Options with { Replay = Recording.OfAnswers(SimulatedAnswer.Of("only one")) });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProviderProfile.Anthropic);

        await model.CompleteAsync(first, Token);

        var beyond = () => model.CompleteAsync(second, Token);

        (await beyond.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(400);

        var stored = (await client.ExchangesAsync(simulator.Run, Token))[1];

        stored.Departed.Should().BeTrue();
        stored.Note.Should().Be("The recording 'recording' holds 1 exchange(s), and this is request 2 of the run.");
        stored.Answer!.Failure.Should().BeEquivalentTo(new { Kind = FailureKind.Status, Status = 400, Message = stored.Note });
        (await client.RunsAsync(Token))[^1].Departures.Should().Be(1);
    }

    [Fact]
    public async Task Replay_Should_AnswerARequestThatDeparts_AndNoteHowItDeparts()
    {
        var simulator = await StartAsync(Options with { Replay = recording, RunName = "lenient" });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProviderProfile.OpenAi);
        var changed = first with { Messages = [first.Messages[0], new(ChatRole.User, "List the directories.")] };
        var longer = second with { Messages = [.. second.Messages, new(ChatRole.Assistant, "extra")] };

        // The recorded answers are supplied in their order, also for requests that are not the recorded ones.
        (await model.CompleteAsync(changed, Token)).Content.Should().Be("list_directory");
        (await model.CompleteAsync(longer, Token)).Content.Should().Be("One file.");

        var exchanges = await client.ExchangesAsync("lenient", Token);

        exchanges.Select(exchange => exchange.Departed).Should().Equal(true, true);
        exchanges[0].Note.Should().Be("The request is not request 1 of the recording 'recorded': message 2 with the role 'user' differs.");
        exchanges[1].Note.Should().Be("The request is not request 2 of the recording 'recorded': it has 5 message(s), and the recorded request has 4.");
        exchanges.Should().OnlyContain(exchange => exchange.Answer!.Failure == null);
        (await client.RunsAsync(Token)).Select(run => (run.Name, run.Departures)).Should().Equal(("recorded", 0), ("lenient", 2));
    }

    [Fact]
    public async Task StrictReplay_Should_RefuseARequestThatDeparts()
    {
        var simulator = await StartAsync(Options with { Replay = recording, Strict = true });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProviderProfile.Google);
        var changed = second with { Messages = [.. second.Messages.Take(3), new(ChatRole.User, "b.txt")] };

        (await model.CompleteAsync(first, Token)).Content.Should().Be("list_directory");

        var departing = () => model.CompleteAsync(changed, Token);

        (await departing.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(400);

        var exchanges = await client.ExchangesAsync(simulator.Run, Token);

        exchanges.Select(exchange => exchange.Departed).Should().Equal(false, true);
        exchanges[1].Note.Should().Be("The request is not request 2 of the recording 'recorded': message 4 with the role 'user' differs.");
        exchanges[1].Answer!.Failure!.Message.Should().Be(exchanges[1].Note);
    }

    [Fact]
    public async Task Replay_Should_TakeARequestWithOtherLineEndsAsTheRecordedOne()
    {
        var windows = new Recording
        {
            Exchanges = [new() { Added = [UserMessage("first line\r\nsecond line")], Answer = SimulatedAnswer.Of("ok") }],
        };
        var simulator = await StartAsync(Options with { Replay = windows, Strict = true });
        var model = ModelOf(simulator, ProviderProfile.OpenAi);

        var actual = await model.CompleteAsync(RequestOf("gpt-4o", (ChatRole.User, "first line\nsecond line")), Token);

        actual.Content.Should().Be("ok");
        (await ClientOf(simulator).RunsAsync(Token))[^1].Departures.Should().Be(0);
    }

    [Fact]
    public async Task Run_Should_BeStartedWhileTheSimulatorRuns_AndReplayAStoredRun()
    {
        var simulator = await StartAsync(Options with { RunName = "live" });
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProviderProfile.OpenAi);

        // A live run with a responder, which is recorded.
        var call = model.CompleteAsync(first, Token);

        await AnswerNextAsync(client, SimulatedAnswer.Of("list_directory"));
        await call;

        // The run is replayed by a new run of the same simulator, and requests are recorded in the new run from then on.
        var replay = await client.StartRunAsync("again", replay: "live", strict: true, Token);

        replay.Should().BeEquivalentTo(new { Name = "again", Source = AnswerSources.Replay, Replays = "live", Strict = true, Current = true, Exchanges = 0 });
        (await client.StatusAsync(Token)).Run.Should().Be("again");
        simulator.Run.Should().Be("again");
        (await model.CompleteAsync(first, Token)).Content.Should().Be("list_directory");

        // And a responder answers again in a run that replays nothing. Without a name the run is named after the time of its start.
        var unnamed = await client.StartRunAsync(cancellationToken: Token);

        unnamed.Name.Should().MatchRegex("^run-[0-9]{8}-[0-9]{6}$");
        unnamed.Source.Should().Be(AnswerSources.Responder);

        var live = model.CompleteAsync(first, Token);

        await AnswerNextAsync(client, SimulatedAnswer.Of("answered by hand"));
        (await live).Content.Should().Be("answered by hand");
        (await client.RunsAsync(Token)).Select(run => (run.Name, run.Exchanges, run.Current)).Should().Equal(
            ("live", 1, false), ("again", 1, false), (unnamed.Name, 1, true));
    }

    [Fact]
    public async Task StartRun_Should_BeRefused_When_ItsNameOrItsRecordingCannotBeUsed()
    {
        var simulator = await StartAsync(Options with { RunName = "live" });
        var client = ClientOf(simulator);
        var waiting = ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(first, Token);

        (await client.NextAsync(TimeSpan.FromSeconds(60), Token)).Should().NotBeNull();

        var taken = () => client.StartRunAsync("live", cancellationToken: Token);
        var invalid = () => client.StartRunAsync("two words", cancellationToken: Token);
        var unknown = () => client.StartRunAsync("next", replay: "nowhere", cancellationToken: Token);
        var unfinished = () => client.StartRunAsync("next", replay: "live", cancellationToken: Token);
        var exportUnfinished = () => client.ExportAsync("live", Token);
        var exportUnknown = () => client.ExportAsync("nowhere", Token);
        var listUnknown = () => client.ExchangesAsync("nowhere", Token);

        (await taken.Should().ThrowAsync<SimulatorException>().WithMessage("A run with the name 'live' exists already.")).Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await invalid.Should().ThrowAsync<SimulatorException>().WithMessage("The name 'two words' cannot be used for a run.*")).Which.Problem.Should().Be(SimulatorProblem.Invalid);
        (await unknown.Should().ThrowAsync<SimulatorException>().WithMessage("No run has the name 'nowhere'.")).Which.Problem.Should().Be(SimulatorProblem.NotFound);
        (await unfinished.Should().ThrowAsync<SimulatorException>().WithMessage("A request of the run 'live' still waits for its answer.")).Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await exportUnfinished.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await exportUnknown.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.NotFound);
        (await listUnknown.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.NotFound);

        // Nothing changed: the run is still the current one, and its request still waits.
        (await client.RunsAsync(Token)).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "live", Current = true, Waiting = 1 });
        await AnswerNextAsync(client, SimulatedAnswer.Of("done"));
        await waiting;
    }

    [Fact]
    public async Task Import_Should_StoreARecordingUnderItsNameOrUnderAnother()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);

        var named = await client.ImportAsync(recording, cancellationToken: Token);
        var numbered = await client.ImportAsync(recording, cancellationToken: Token);
        var renamed = await client.ImportAsync(recording, "renamed", Token);
        var script = await client.ImportAsync(Recording.OfAnswers(SimulatedAnswer.Of("a")), cancellationToken: Token);

        named.Should().BeEquivalentTo(new { Name = "recorded", Source = AnswerSources.Recording, Exchanges = 2, Waiting = 0, Current = false });
        numbered.Name.Should().Be("recorded-2");
        renamed.Name.Should().Be("renamed");
        script.Name.Should().Be("recording");

        var taken = () => client.ImportAsync(recording, "renamed", Token);
        var invalid = () => client.ImportAsync(recording with { Version = 2 }, cancellationToken: Token);

        (await taken.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await invalid.Should().ThrowAsync<SimulatorException>().WithMessage("The recording cannot be used: it has the version 2*")).Which.Problem.Should().Be(SimulatorProblem.Invalid);

        // What comes out of the store is what went in.
        var exported = await client.ExportAsync("renamed", Token);

        exported.Run.Should().Be("renamed");
        (exported with { Run = "recorded" }).ToJson().Should().Be(recording.ToJson());
        (await client.ExchangeAsync((await client.ExchangesAsync("recorded", Token))[1].Id, Token)).Messages.Should().HaveCount(4);
    }
}
