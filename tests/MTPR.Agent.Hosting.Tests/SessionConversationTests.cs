using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Hosting.Tests.TestDoubles;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionConversationTests : HostingTest
{
    private const string client = "tests";

    private static readonly TimeSpan longestRun = TimeSpan.FromMinutes(2);

    [Fact]
    public async Task Message_Should_GoOnWithTheMessagesBeforeIt()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        ScriptedModel model = new("It greets people.", "It greets them in English.", "Hello.");

        var first = await answerAsync(session, SessionTask.Message("What does the sample do?"), model);
        var second = await answerAsync(session, SessionTask.Message("In which language?"), model);
        var other = await answerAsync(session, SessionTask.Message("Hello?", startsConversation: true), model);

        first.Result!.Status.Should().Be(AgentStatus.Succeeded);
        second.Result!.Summary.Should().Be("It greets them in English.");
        new[] { first.Message, second.Message, other.Message }.Should().Equal(new SessionMessage(1, 1), new SessionMessage(1, 2), new SessionMessage(2, 1));

        // The model gets the messages before with the second message, and none of them once a new conversation started.
        contentsOf(model.Requests[1]).Should().ContainInOrder("What does the sample do?", "It greets people.");
        contentsOf(model.Requests[1])[^1].Should().Contain("In which language?");
        contentsOf(model.Requests[2]).Should().NotContain("What does the sample do?").And.HaveCount(2);

        // Clients find the messages of a conversation in the events, and learn at the end of each which files it changed.
        var events = session.EventsAfter(0);

        events.OfType<RunStartedEvent>().Select(started => started.Message).Should().Equal(first.Message, second.Message, other.Message);
        events.OfType<RunEndedEvent>().Should().OnlyContain(ended => ended.ChangedPaths!.Count == 0);
        second.ChangedPaths.Should().BeEmpty();

        AuditEntries().Where(entry => entry.GetProperty("kind").GetString() == "session.run.started").Select(entry => entry.GetProperty("data").GetRawText())
            .Should().Equal(
                """{"session":"session-1","task":"Message","identifier":"","client":"tests","conversation":1,"message":1}""",
                """{"session":"session-1","task":"Message","identifier":"","client":"tests","conversation":1,"message":2}""",
                """{"session":"session-1","task":"Message","identifier":"","client":"tests","conversation":2,"message":1}""");
    }

    [Fact]
    public async Task Message_Should_NameTheFilesThatItChanged_AlsoWhenItDidNotSucceed()
    {
        await using SessionHost host = new();
        var settings = SettingsOf("""{ "model": "scripted", "maxIterations": 1, "permissions": { "mode": "autonomous" } }""");
        var session = host.Open(new() { Workspace = Workspace, Settings = settings });
        ScriptedModel model = new(ScriptedModel.ToolCall("write_file", """{"path":"notes.md","content":"# Notes\\n"}"""), "The notes are written.");

        var changing = await answerAsync(session, SessionTask.Message("Write notes."), model);
        var answering = await answerAsync(session, SessionTask.Message("Is it done?"), model);

        changing.Result!.Status.Should().NotBe(AgentStatus.Succeeded, "the message has one step, and a change needs a build, a test run and a review");
        changing.ChangedPaths.Should().Equal("notes.md");
        answering.ChangedPaths.Should().BeEmpty("every message names its own changes");
        session.EventsAfter(0).OfType<RunEndedEvent>().Select(ended => string.Join(',', ended.ChangedPaths!)).Should().Equal("notes.md", string.Empty);
    }

    [Fact]
    public async Task ATaskOfItsOwn_Should_NotBecomeAPartOfTheConversation()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        ScriptedModel model = new("It greets people.", "The task is done.", "In English.");

        await answerAsync(session, SessionTask.Message("What does the sample do?"), model);

        var task = await answerAsync(session, SessionTask.Coding("Explain the sample."), model);
        var next = await answerAsync(session, SessionTask.Message("In which language?"), model);

        task.Message.Should().BeNull();
        task.ChangedPaths.Should().BeNull();
        next.Message.Should().Be(new SessionMessage(1, 2));
        contentsOf(model.Requests[1]).Should().NotContain("What does the sample do?");
        contentsOf(model.Requests[2]).Should().Contain("What does the sample do?").And.NotContain("Explain the sample.");

        var events = session.EventsAfter(0);

        events.OfType<RunStartedEvent>().Single(started => started.Run == task.Id).Message.Should().BeNull();
        events.OfType<RunEndedEvent>().Single(ended => ended.Run == task.Id).ChangedPaths.Should().BeNull();
    }

    [Fact]
    public async Task Message_Should_ComeWithADigestOfTheMessagesBefore_WhenAnotherServiceAnswers()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        ScriptedModel model = new("It greets people.", "In English.", "To everyone.");

        await answerAsync(session, SessionTask.Message("What does the sample do?"), model, "one");
        await answerAsync(session, SessionTask.Message("In which language?"), model, "one");

        kindsOf(session).Should().NotContain(AgentEventKind.ConversationDigested);

        await answerAsync(session, SessionTask.Message("To whom?"), model, "another");

        kindsOf(session).Should().ContainSingle(kind => kind == AgentEventKind.ConversationDigested);
        contentsOf(model.Requests[2]).Should().HaveCount(2, "the messages before come as one text, and not as they were sent to the other service");
    }

    [Fact]
    public async Task Message_Should_LeaveItsNumberToTheNextOne_WhenItsRunCannotStart()
    {
        await using SessionHost host = new();
        var settings = ReadOnlySettings();
        var file = settings.Files.Single();
        var usable = File.ReadAllText(file);
        var session = host.Open(new() { Workspace = Workspace, Settings = settings });
        ScriptedModel model = new("It greets people.", "In English.");

        File.WriteAllText(file, """{ "model": "scripted", "limits": { "maxCost": 1 } }""");

        var refused = () => session.Start(SessionTask.Message("What does the sample do?"), model, client);

        refused.Should().Throw<HostingException>().WithMessage("A cost limit needs the price of the model 'scripted'*");
        File.WriteAllText(file, usable);

        (await answerAsync(session, SessionTask.Message("What does the sample do?"), model)).Message.Should().Be(new SessionMessage(1, 1));

        File.WriteAllText(file, "{");
        refused.Should().Throw<HostingException>();
        File.WriteAllText(file, usable);

        (await answerAsync(session, SessionTask.Message("In which language?"), model)).Message.Should().Be(new SessionMessage(1, 2));
        session.Runs.Should().HaveCount(2);
    }

    [Fact]
    public async Task Message_Should_NeedAModel_AndAServiceThatIsNotNull()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        var withoutModel = () => session.Start(SessionTask.Message("Hello?"), null, client);
        var withoutService = () => session.Start(SessionTask.Message("Hello?"), new ScriptedModel(), client, null!);

        withoutModel.Should().Throw<ArgumentNullException>().WithParameterName("model");
        withoutService.Should().Throw<ArgumentNullException>().WithParameterName("service");
    }

    private static List<string> contentsOf(LanguageModelRequest request) => [.. request.Messages.Select(message => message.Content)];

    private static IEnumerable<AgentEventKind> kindsOf(Session session) => session.EventsAfter(0).OfType<AgentProgressEvent>().Select(progress => progress.Event.Kind);

    private static async Task<SessionRun> answerAsync(Session session, SessionTask task, ScriptedModel model, string service = "")
    {
        var run = session.Start(task, model, client, service);

        await run.Completion.WaitAsync(longestRun, Token);

        return run;
    }
}
