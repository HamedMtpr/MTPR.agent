using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Cli.Tests.TestDoubles;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Tests;

public sealed class MessageCommandTests : CliTest
{
    [Fact]
    public async Task Message_Should_GoOnWithTheMessagesBeforeIt()
    {
        ScriptedModel second = new("People whom it knows.");

        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));
        Models.Enqueue(second);

        var first = await CliAsync(["message", "What", "does", "the", "sample", "do?"]);
        var next = await CliAsync(["message", "--conversation", "current", "Whom does it greet?"]);

        first.ExitCode.Should().Be(CliCommandLine.Succeeded, first.Error);
        first.Output.Should().StartWith($"Session session-1 opened on '{Workspace}'.")
            .And.Contain("Run run-1 started by console: message 1 of conversation 1: What does the sample do?")
            .And.Contain(Answer + Environment.NewLine + "No file changed." + Environment.NewLine);
        next.ExitCode.Should().Be(CliCommandLine.Succeeded, next.Error);
        next.Output.Should().StartWith($"Session session-1 on '{Workspace}'.")
            .And.Contain("Run run-2 started by console: message 2 of conversation 1: Whom does it greet?")
            .And.Contain("People whom it knows.");
        second.Requests.Should().ContainSingle().Which.Messages.Select(message => message.Content)
            .Should().Contain(text => text.Contains("What does the sample do?", StringComparison.Ordinal))
            .And.Contain(Answer);
    }

    [Fact]
    public async Task Message_Should_StartANewConversation()
    {
        ScriptedModel second = new("People.");

        Models.Enqueue(new ScriptedModel(Answer));
        Models.Enqueue(second);

        await CliAsync(["message", "What does the sample do?"]);
        var actual = await CliAsync(["message", "--conversation", "new", "Whom does it greet?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().Contain("Run run-2 started by console: message 1 of conversation 2: Whom does it greet?");
        second.Requests.Should().ContainSingle().Which.Messages.Select(message => message.Content)
            .Should().NotContain(text => text.Contains("What does the sample do?", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Message_Should_ShowTheDifferenceThatTheUserIsAskedToApprove()
    {
        var file = Path.Combine(Root, "manual.json");
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await File.WriteAllTextAsync(file, """{ "permissions": { "mode": "default" } }""", Token);
        await CliAsync(["settings", "--session", session.Id, "--change", file]);
        Models.Enqueue(new ScriptedModel(ScriptedModel.ToolCall("write_file", """{"path":"README.md","content":"# Sample\nThe sample greets everybody.\n"}"""), Answer));

        var actual = await CliAsync(["message", "Say that it greets everybody."], "n\n");

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.ReplaceLineEndings("\n").Should().Contain(
            """
                 modified README.md (+1 -1)
                 @@ -1,2 +1,2 @@
                  # Sample
                 -The sample greets people.
                 +The sample greets everybody.
                 Without an answer it counts as denied at
            """.ReplaceLineEndings("\n"));
        actual.Output.Should().Contain("Approval run-1-approval-1 denied by console.").And.Contain("No file changed.");
        (await File.ReadAllTextAsync(Path.Combine(Workspace, "README.md"), Token)).Should().Contain("greets people");
    }

    [Fact]
    public async Task Message_Should_FailWhileTheAnswerToAnotherOneIsBeingWritten()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Message("What does the sample do?"), Token);

        var actual = await CliAsync(["message", "Whom does it greet?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Failed);
        actual.Error.Should().Contain("The session 'session-1' runs 'run-1'. A session runs one task at a time.");
    }
}
