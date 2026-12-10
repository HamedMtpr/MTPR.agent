using System.Text.Json;
using Microsoft.Data.Sqlite;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;
using MTPR.Agent.ProviderSimulator.Recordings;
using MTPR.Agent.ProviderSimulator.Store;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Store;

public sealed class ExchangeStoreTests : UnitTest, IDisposable
{
    private static readonly DateTimeOffset now = new(2026, 12, 9, 18, 30, 0, TimeSpan.Zero);
    private static readonly ConversationMessage system = new(ConversationMessage.System, "You are an agent.");
    private static readonly ConversationMessage task = new(ConversationMessage.User, "List the files.");
    private static readonly ConversationMessage toolCall = new(ConversationMessage.Assistant, "list_directory");
    private static readonly ConversationMessage toolResult = new(ConversationMessage.User, "a.txt\nb.txt");

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-store-" + Guid.NewGuid().ToString("N"));
    private readonly List<ExchangeStore> stores = [];

    private string databasePath => Path.Combine(root, "nested", "simulator.db");

    public void Dispose()
    {
        stores.ForEach(store => store.Dispose());
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void Constructor_Should_CreateTheDatabaseAndItsDirectory()
    {
        var store = open();

        File.Exists(databasePath).Should().BeTrue();
        store.DatabasePath.Should().Be(Path.GetFullPath(databasePath));
        store.ListRuns().Should().BeEmpty();
        store.ListWaiting().Should().BeEmpty();
    }

    [Fact]
    public void Constructor_Should_KeepWhatAnEarlierSimulatorStored()
    {
        var first = open();
        var run = first.CreateRun("kept", AnswerSources.Responder, replays: null, strict: false, now);
        var exchange = first.AddExchange(run.Id, "openai", callOf(system, task), now);

        first.Finish(exchange.Id, ExchangeStates.Answered, SimulatedAnswer.Of("done"), AnswerSources.Responder, note: null, departed: false, completionTokens: 1, now);
        first.Dispose();

        var second = open();

        second.FindRun("kept")!.Exchanges.Should().Be(1);
        second.FindExchange(exchange.Id)!.Answer.Should().Be(SimulatedAnswer.Of("done"));
    }

    [Fact]
    public void Constructor_Should_GiveUpTheRequestsThatAnEarlierSimulatorLeftWaiting()
    {
        var first = open();
        var run = first.CreateRun("interrupted", AnswerSources.Responder, replays: null, strict: false, now);
        var exchange = first.AddExchange(run.Id, "openai", callOf(system, task), now);

        first.Dispose();

        var actual = open().FindExchange(exchange.Id)!;

        actual.State.Should().Be(ExchangeStates.Abandoned);
        actual.Answer.Should().Be(SimulatedAnswer.Failing(FailureKind.Disconnect));
        actual.AnsweredBy.Should().Be(AnswerSources.Simulator);
        actual.Note.Should().Be("The simulator stopped before there was an answer.");
        actual.AnsweredAt.Should().Be(now);
    }

    [Fact]
    public void Constructor_Should_Refuse_When_AnotherSimulatorUsesTheDatabase()
    {
        open();

        var actual = () => new ExchangeStore(databasePath);

        actual.Should().Throw<SimulatorException>()
            .WithMessage($"The database '{Path.GetFullPath(databasePath)}' cannot be used. Another simulator uses it.")
            .Which.Problem.Should().Be(SimulatorProblem.Conflict);
    }

    [Fact]
    public void Constructor_Should_Refuse_When_TheFileIsNoDatabase()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        File.WriteAllText(databasePath, string.Join(' ', Enumerable.Repeat("This is a text file and no database.", 100)));

        var actual = () => new ExchangeStore(databasePath);

        actual.Should().Throw<SimulatorException>()
            .WithMessage($"The database '{Path.GetFullPath(databasePath)}' cannot be used. *")
            .Which.Message.Should().NotContain("Another simulator");
    }

    [Fact]
    public void Constructor_Should_Refuse_When_TheDatabaseHasAnotherVersion()
    {
        open().Dispose();

        using (SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString()))
        {
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = "PRAGMA user_version = 7;";
            command.ExecuteNonQuery();
        }

        var actual = () => new ExchangeStore(databasePath);

        actual.Should().Throw<SimulatorException>()
            .WithMessage($"The database '{Path.GetFullPath(databasePath)}' has the version 7, and this simulator works with the version 1. Use another file.")
            .Which.Problem.Should().Be(SimulatorProblem.Conflict);

        // The file is not held by the store that refused it.
        File.Delete(databasePath);
    }

    [Fact]
    public void CreateRun_Should_StoreARun()
    {
        var store = open();

        var actual = store.CreateRun("first", AnswerSources.Replay, replays: "recorded", strict: true, now);

        actual.Should().BeEquivalentTo(new SimulatorRun { Name = "first", Source = AnswerSources.Replay, Replays = "recorded", Strict = true, CreatedAt = now });
        actual.Id.Should().BePositive();
        store.FindRun("first").Should().Be(actual);
        store.FindRun("other").Should().BeNull();
        store.CreateRun("second", AnswerSources.Responder, replays: null, strict: false, now).Replays.Should().BeNull();
        store.ListRuns().Select(run => run.Name).Should().Equal("first", "second");
    }

    [Fact]
    public void CreateRun_Should_RefuseANameThatIsTaken()
    {
        var store = open();

        store.CreateRun("taken", AnswerSources.Responder, replays: null, strict: false, now);

        var actual = () => store.CreateRun("taken", AnswerSources.Responder, replays: null, strict: false, now);

        actual.Should().Throw<SimulatorException>().WithMessage("A run with the name 'taken' exists already.")
            .Which.Problem.Should().Be(SimulatorProblem.Conflict);
    }

    [Fact]
    public void CreateRun_Should_RefuseANameThatDoesNotFitAnAddress()
    {
        var actual = () => open().CreateRun("two words", AnswerSources.Responder, replays: null, strict: false, now);

        actual.Should().Throw<SimulatorException>().WithMessage("The name 'two words' cannot be used for a run. *")
            .Which.Problem.Should().Be(SimulatorProblem.Invalid);
    }

    [Fact]
    public void FreeRunName_Should_AddANumberToANameThatIsTaken()
    {
        var store = open();

        store.FreeRunName("tour").Should().Be("tour");
        store.CreateRun("tour", AnswerSources.Responder, replays: null, strict: false, now);
        store.FreeRunName("tour").Should().Be("tour-2");
        store.CreateRun("tour-2", AnswerSources.Responder, replays: null, strict: false, now);
        store.FreeRunName("tour").Should().Be("tour-3");
    }

    [Fact]
    public void AddExchange_Should_StoreARequestThatWaits()
    {
        var store = open();
        var run = store.CreateRun("run", AnswerSources.Responder, replays: null, strict: false, now);

        var actual = store.AddExchange(run.Id, "anthropic", callOf(system, task) with { Streamed = true }, now);

        actual.Id.Should().BePositive();
        actual.Run.Should().Be("run");
        actual.RunId.Should().Be(run.Id);
        actual.Sequence.Should().Be(1);
        actual.Provider.Should().Be("anthropic");
        actual.Model.Should().Be("model-1");
        actual.Streamed.Should().BeTrue();
        actual.State.Should().Be(ExchangeStates.Waiting);
        actual.Extends.Should().BeNull();
        actual.Added.Should().Equal(system, task);
        actual.Messages.Should().BeNull();
        actual.MessageCount.Should().Be(2);
        actual.ConversationHash.Should().Be(ConversationHash.Prefixes([system, task])[1]);
        actual.Parameters.GetProperty("temperature").GetDouble().Should().Be(0.2);
        actual.Answer.Should().BeNull();
        actual.AnsweredBy.Should().BeNull();
        actual.Note.Should().BeNull();
        actual.Departed.Should().BeFalse();

        // 17 and 15 characters are 32 characters, which count as 8 tokens.
        actual.PromptTokens.Should().Be(8);
        actual.CompletionTokens.Should().Be(0);
        actual.ReceivedAt.Should().Be(now);
        actual.AnsweredAt.Should().BeNull();
        store.ListWaiting().Should().ContainSingle().Which.Id.Should().Be(actual.Id);
        store.FindRun("run").Should().BeEquivalentTo(new { Exchanges = 1, Waiting = 1, Departures = 0 });
    }

    [Fact]
    public void AddExchange_Should_StoreWhatARequestAddsToTheConversationThatItContinues()
    {
        var store = open();
        var run = store.CreateRun("run", AnswerSources.Responder, replays: null, strict: false, now);

        var first = store.AddExchange(run.Id, "openai", callOf(system, task), now);
        var second = store.AddExchange(run.Id, "openai", callOf(system, task, toolCall, toolResult), now);
        var third = store.AddExchange(run.Id, "openai", callOf(system, task, toolCall, toolResult, new(ConversationMessage.Assistant, "done")), now);

        first.Extends.Should().BeNull();
        second.Extends.Should().Be(1);
        second.Added.Should().Equal(toolCall, toolResult);
        second.MessageCount.Should().Be(4);
        third.Sequence.Should().Be(3);

        // The longest conversation that the request continues is the one that it extends.
        third.Extends.Should().Be(2);
        third.Added.Should().ContainSingle().Which.Text.Should().Be("done");
        store.Conversation(first).Should().Equal(system, task);
        store.Conversation(second).Should().Equal(system, task, toolCall, toolResult);
        store.Conversation(third).Should().HaveCount(5).And.StartWith([system, task, toolCall, toolResult]);
    }

    [Fact]
    public void AddExchange_Should_StoreARequestThatIsSentAgainAsOneThatAddsNothing()
    {
        var store = open();
        var run = store.CreateRun("run", AnswerSources.Responder, replays: null, strict: false, now);

        var first = store.AddExchange(run.Id, "openai", callOf(system, task), now);
        var again = store.AddExchange(run.Id, "openai", callOf(system, task), now);
        var third = store.AddExchange(run.Id, "openai", callOf(system, task), now);

        again.Extends.Should().Be(1);
        again.Added.Should().BeEmpty();
        again.MessageCount.Should().Be(2);
        again.ConversationHash.Should().Be(first.ConversationHash);
        again.PromptTokens.Should().Be(first.PromptTokens);

        // Of two requests with the same conversation, the later one is extended.
        third.Extends.Should().Be(2);
        store.Conversation(third).Should().Equal(system, task);
    }

    [Fact]
    public void AddExchange_Should_StartAConversation_When_NoEarlierRequestIsItsBeginning()
    {
        var store = open();
        var run = store.CreateRun("run", AnswerSources.Responder, replays: null, strict: false, now);
        var other = store.CreateRun("other", AnswerSources.Responder, replays: null, strict: false, now);

        store.AddExchange(run.Id, "openai", callOf(system, task, toolCall), now);

        // A shorter conversation, a conversation with another beginning, and the same conversation in another run extend nothing.
        var shorter = store.AddExchange(run.Id, "openai", callOf(system, task), now);
        var reviewer = store.AddExchange(run.Id, "openai", callOf(new(ConversationMessage.System, "You are a reviewer."), task, toolCall, toolResult), now);
        var elsewhere = store.AddExchange(other.Id, "openai", callOf(system, task, toolCall, toolResult), now);

        shorter.Extends.Should().BeNull();
        reviewer.Extends.Should().BeNull();
        reviewer.Added.Should().HaveCount(4);
        elsewhere.Extends.Should().BeNull();
        elsewhere.Sequence.Should().Be(1);
        store.ListExchanges(run.Id).Select(exchange => exchange.Sequence).Should().Equal(1, 2, 3);
        store.ListExchanges(other.Id).Should().ContainSingle();
    }

    [Fact]
    public void Finish_Should_StoreTheAnswerAndTheState()
    {
        var store = open();
        var run = store.CreateRun("run", AnswerSources.Replay, replays: "recorded", strict: false, now);
        var exchange = store.AddExchange(run.Id, "openai", callOf(system, task), now);
        var answer = SimulatedAnswer.Of("first line\nsecond line") with { DelayMilliseconds = 5 };

        var actual = store.Finish(exchange.Id, ExchangeStates.Answered, answer, AnswerSources.Replay, "It differs.", departed: true, completionTokens: 6, now.AddSeconds(3));

        actual.State.Should().Be(ExchangeStates.Answered);
        actual.Answer.Should().Be(answer);
        actual.AnsweredBy.Should().Be(AnswerSources.Replay);
        actual.Note.Should().Be("It differs.");
        actual.Departed.Should().BeTrue();
        actual.CompletionTokens.Should().Be(6);
        actual.AnsweredAt.Should().Be(now.AddSeconds(3));
        store.ListWaiting().Should().BeEmpty();
        store.FindRun("run").Should().BeEquivalentTo(new { Exchanges = 1, Waiting = 0, Departures = 1 });
        store.FindExchange(exchange.Id + 1).Should().BeNull();
    }

    [Fact]
    public void ImportRun_Should_StoreARecordingAsARunWhoseExchangesHaveTheirAnswers()
    {
        var store = open();
        var live = store.CreateRun("live", AnswerSources.Responder, replays: null, strict: false, now);
        var liveFirst = store.AddExchange(live.Id, "openai", callOf(system, task), now);
        var liveSecond = store.AddExchange(live.Id, "openai", callOf(system, task, toolCall, toolResult), now);
        Recording recording = new()
        {
            Exchanges =
            [
                new() { Provider = "openai", Model = "model-1", Added = [system, task], Answer = SimulatedAnswer.Of("list_directory") },
                new() { Provider = "google", Model = "model-2", Streamed = true, Extends = 1, Added = [toolCall, toolResult], Answer = SimulatedAnswer.Failing(FailureKind.Status, 503) },
                new() { Extends = 2, Answer = SimulatedAnswer.Of("done") },
                new() { Answer = SimulatedAnswer.Of("an answer of a script") },
            ],
        };

        var actual = store.ImportRun("recorded", recording, now);

        actual.Should().BeEquivalentTo(new { Name = "recorded", Source = AnswerSources.Recording, Exchanges = 4, Waiting = 0, Departures = 0 });

        var exchanges = store.ListExchanges(actual.Id);

        exchanges.Select(exchange => exchange.State).Should().AllBe(ExchangeStates.Answered);
        exchanges.Select(exchange => exchange.AnsweredBy).Should().AllBe(AnswerSources.Recording);
        exchanges.Select(exchange => exchange.Extends).Should().Equal(null, 1, 2, null);
        exchanges.Select(exchange => exchange.MessageCount).Should().Equal(2, 4, 4, 0);
        exchanges.Select(exchange => exchange.Provider).Should().Equal("openai", "google", string.Empty, string.Empty);
        exchanges.Select(exchange => exchange.Model).Should().Equal("model-1", "model-2", string.Empty, string.Empty);
        exchanges[1].Streamed.Should().BeTrue();
        exchanges[1].Answer.Should().Be(SimulatedAnswer.Failing(FailureKind.Status, 503));
        exchanges[1].AnsweredAt.Should().Be(now);
        exchanges[3].ConversationHash.Should().BeEmpty();
        exchanges[3].PromptTokens.Should().Be(0);

        // A recorded request has the hash and the size of the same request when it arrives from a provider.
        exchanges[0].ConversationHash.Should().Be(liveFirst.ConversationHash);
        exchanges[1].ConversationHash.Should().Be(liveSecond.ConversationHash);
        exchanges[2].ConversationHash.Should().Be(liveSecond.ConversationHash);
        exchanges[1].PromptTokens.Should().Be(liveSecond.PromptTokens);
        store.Conversation(exchanges[2]).Should().Equal(system, task, toolCall, toolResult);
        store.Conversation(exchanges[3]).Should().BeEmpty();
        exchanges[0].Parameters.ValueKind.Should().Be(JsonValueKind.Object);
    }

    [Fact]
    public void ImportRun_Should_StoreNothing_When_TheNameIsTaken()
    {
        var store = open();

        store.CreateRun("taken", AnswerSources.Responder, replays: null, strict: false, now);

        var actual = () => store.ImportRun("taken", Recording.OfAnswers(SimulatedAnswer.Of("a")), now);

        actual.Should().Throw<SimulatorException>().WithMessage("A run with the name 'taken' exists already.");
        store.ListRuns().Should().ContainSingle().Which.Exchanges.Should().Be(0);
    }

    private ExchangeStore open()
    {
        ExchangeStore store = new(databasePath);

        stores.Add(store);

        return store;
    }

    private static ProviderCall callOf(params ConversationMessage[] messages) =>
        new("model-1", messages, Streamed: false, MaxOutputTokens: null, Parameters: """{"temperature":0.2}""");
}
