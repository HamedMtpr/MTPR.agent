using MTPR.Agent.Client;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class ConversationTests : ServiceTest
{
    [Fact]
    public async Task Message_Should_GoOnWithTheConversation_AndNameItsPlaceInIt()
    {
        ScriptedModel model = new("It greets people.", "In English.", "Hello.");

        Models.Enqueue(model);
        Models.Enqueue(model);
        Models.Enqueue(model);

        var session = await OpenAsync();
        var first = await answerAsync(session, TaskRequest.Message("What does the sample do?"));
        var second = await answerAsync(session, TaskRequest.Message("In which language?"));
        var other = await answerAsync(session, TaskRequest.Message("Hello?", newConversation: true));

        first.Task.Should().Be(new TaskInfo("message", "What does the sample do?", "general", "", "") { Conversation = 1, Message = 1 });
        second.Task.Should().Be(new TaskInfo("message", "In which language?", "general", "", "") { Conversation = 1, Message = 2 });
        other.Task.Should().Be(new TaskInfo("message", "Hello?", "general", "", "") { Conversation = 2, Message = 1 });
        second.Result!.Summary.Should().Be("In English.");
        second.Result.ChangedFiles.Should().BeEmpty();

        // The second message comes with the ones before it, and a new conversation starts without them.
        model.Requests[1].Messages.Select(message => message.Content).Should().ContainInOrder("What does the sample do?", "It greets people.");
        model.Requests[2].Messages.Should().HaveCount(2);

        // A client that opens the session later finds the messages in its runs, and their places in the events.
        var found = await Client.GetSessionAsync(session.Id, Token);
        var started = (await eventsAsync(session)).Where(happened => happened.Type == ServiceEventTypes.RunStarted);

        found.Runs.Select(run => run.Task).Should().Equal(first.Task, second.Task, other.Task);
        started.Select(happened => happened.Task).Should().Equal(first.Task, second.Task, other.Task);
    }

    [Fact]
    public async Task Approval_Should_ShowTheChangesThatItIsAbout_AndTheEventsAndTheResultWhatBecameOfThem()
    {
        await File.WriteAllTextAsync(SettingsFile, """{ "model": "scripted", "maxIterations": 5, "permissions": { "mode": "default" } }""", Token);

        // The run fails after its change, because a change that nobody built and tested is no answer.
        Models.Enqueue(new ScriptedModel(
            ScriptedModel.ToolCall("write_file", """{"path":"README.md","content":"# Sample\nIt greets people politely.\n"}"""),
            new LanguageModelException("The service of the provider is gone.")));

        var session = await OpenAsync();
        var run = await Client.StartRunAsync(session.Id, TaskRequest.Message("Be polite in the README."), Token);
        var asked = (await FirstAsync(session.Id, ServiceEventTypes.ApprovalRequested)).Approval!;
        var expected = new { Path = "README.md", Type = "modified", AddedLines = 1, DeletedLines = 1, OldPath = (string?)null };

        asked.Action.Should().Be("write_file");
        asked.Changes.Should().ContainSingle().Which.Should().BeEquivalentTo(expected);
        asked.Changes[0].Difference.Should().Contain("-The sample greets people.\n+It greets people politely.");
        (await Client.GetRunAsync(session.Id, run.Id, Token)).PendingApprovals.Should().ContainSingle().Which.Should().BeEquivalentTo(asked);

        await Client.AnswerAsync(session.Id, run.Id, asked.Id, approved: true, Token);

        var events = await EventsUntilEndAsync(session.Id);
        var calls = events.Where(happened => happened.Call is not null).ToList();

        // The call is described when it starts and again when it ended, with what came of it.
        calls.Select(happened => (happened.Kind, happened.Call!.Id, happened.Call.Tool, happened.Call.Status)).Should().Equal(
            ("toolStarted", "call-1-1", "write_file", null),
            ("toolCompleted", "call-1-1", "write_file", "succeeded"));
        calls[0].Call!.Arguments.GetProperty("path").GetString().Should().Be("README.md");
        calls[0].Call.Should().BeEquivalentTo(new { Parent = (string?)null, Result = (string?)null, FurtherChanges = 0, Tests = (TestsInfo?)null });
        calls[0].Call!.Changes.Should().BeEmpty();
        calls[1].Call!.Changes.Should().ContainSingle().Which.Should().BeEquivalentTo(asked.Changes[0]);
        calls[1].Call!.Result.Should().NotBeEmpty();

        // A message says which files it changed, also when its run failed.
        events[^1].Result!.Status.Should().Be("failed");
        events[^1].Result!.ChangedFiles.Should().Equal("README.md");
        (await Client.GetRunAsync(session.Id, run.Id, Token)).Result!.ChangedFiles.Should().Equal("README.md");
    }

    [Fact]
    public async Task Message_Should_ComeWithADigest_OnlyWhenAnotherProviderAnswersIt()
    {
        const string shortened = "The agent program shortened its earlier messages";

        await using var one = await FakeProvider.StartAsync("It greets people.");
        await using var another = await FakeProvider.StartAsync("To everyone.");
        var client = ClientOf(await StartAsync(OptionsOf("providers") with { Models = null }));

        await client.ChangeProviderAsync(new("openai-compatible", one.Address.ToString()), Token);

        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await answerAsync(session, TaskRequest.Message("What does the sample do?"), client);
        await answerAsync(session, TaskRequest.Message("In which language?"), client);

        one.Bodies.Should().HaveCount(2).And.OnlyContain(body => !body.Contains(shortened, StringComparison.Ordinal));

        // The same provider at another address is another service, and the messages of the one before are not sent to it as they were.
        await client.ChangeProviderAsync(new("openai-compatible", another.Address.ToString()), Token);
        await answerAsync(session, TaskRequest.Message("To whom?"), client);

        another.Bodies.Should().ContainSingle().Which.Should().Contain(shortened);
        (await eventsAsync(session, client)).Should().ContainSingle(happened => happened.Kind == "conversationDigested");
    }

    /// <summary>
    /// Sends a task and waits for the end of its run.
    /// </summary>
    private async Task<RunInfo> answerAsync(SessionInfo session, TaskRequest task, AgentServiceClient? client = null)
    {
        var used = client ?? Client;
        var before = (await used.GetSessionAsync(session.Id, Token)).LastSequence;
        var run = await used.StartRunAsync(session.Id, task, Token);

        await EventsUntilEndAsync(session.Id, before, used);

        return await used.GetRunAsync(session.Id, run.Id, Token);
    }

    /// <summary>
    /// Gets the events of a session that does not work.
    /// </summary>
    private async Task<List<ServiceEvent>> eventsAsync(SessionInfo session, AgentServiceClient? client = null)
    {
        var used = client ?? Client;
        var last = (await used.GetSessionAsync(session.Id, Token)).LastSequence;

        return await used.FollowAsync(session.Id, 0, Token).TakeWhile(happened => happened.Sequence < last).ToListAsync(Token);
    }
}
