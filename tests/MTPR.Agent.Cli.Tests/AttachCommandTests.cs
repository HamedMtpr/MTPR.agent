using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Cli.Tests.TestDoubles;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Cli.Tests;

public sealed class AttachCommandTests : CliTest
{
    [Fact]
    public async Task Attach_Should_FollowTheRunThatWorks_FromItsStart_AndAnswerItsRequest()
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        // Another client started the run, and nobody follows it yet: its request for approval waits.
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Coding("Read the README."), Token);
        await requestAsync(session.Id, "run-1-approval-1");

        var actual = await CliAsync(["attach", "--approve", "yes"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().StartWith($"Session session-1 on '{Workspace}'.")
            .And.Contain("Run run-1 started by desktop: coding task: Read the README.")
            .And.Contain("Approval run-1-approval-1 approved by console.")
            .And.Contain("Run run-1 ended: succeeded");
    }

    [Fact]
    public async Task Attach_Should_AskOnlyAboutTheRequestThatStillWaits_WhenAnotherClientAnsweredTheOneBefore()
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var run = await Other.StartRunAsync(session.Id, TaskRequest.Coding("Read the README."), Token);

        await requestAsync(session.Id, "run-1-approval-1");
        await Other.AnswerAsync(session.Id, run.Id, "run-1-approval-1", approved: true, Token);
        await requestAsync(session.Id, "run-1-approval-2");

        // The user has one line for the one request that waits.
        var actual = await CliAsync(["attach"], input: "y" + Environment.NewLine);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().Contain("Approval run-1-approval-1 approved by desktop.")
            .And.NotContain("Approve run-1-approval-1")
            .And.Contain("Approve run-1-approval-2 (read_file)? [y/N] ")
            .And.Contain("Approval run-1-approval-2 approved by console.")
            .And.NotContain("The input ended");
    }

    [Fact]
    public async Task Attach_Should_ShowTheLatestRun_AndStopIt_WhenTheUserPressesCtrlC()
    {
        Models.Enqueue(new ScriptedModel(Answer));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Coding("Greet Ada."), Token);

        while ((await Other.GetSessionAsync(session.Id, Token)).ActiveRun is not null)
        {
            await Task.Delay(20, Token);
        }

        await Other.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        using WatchedWriter output = new();
        using CancellationTokenSource stop = new();

        var attached = CliAsync(["attach", "--session", "session-1"], output: output, stop: stop);

        await output.WaitForAsync("Run run-2 started");
        await stop.CancelAsync();

        var actual = await attached;

        actual.ExitCode.Should().Be(CliCommandLine.NotSucceeded);
        actual.Output.Should().NotContain("Greet Ada.").And.Contain("Stopping run-2.").And.Contain("Run run-2 ended: cancelled");
    }

    [Fact]
    public async Task Attach_Should_ShowARunThatEnded()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        while ((await Other.GetSessionAsync(session.Id, Token)).ActiveRun is not null)
        {
            await Task.Delay(20, Token);
        }

        var actual = await CliAsync(["attach", "--workspace", Workspace]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().Contain("Run run-1 ended: succeeded").And.Contain(Answer);
    }

    [Fact]
    public async Task Attach_Should_FindTheSessionOfTheWorkspace_WhenALinkLeadsToIt()
    {
        await DirectoryLink.CreateAsync(Path.Combine(Root, "link"), Workspace, Token);
        await Other.OpenSessionAsync(new(Workspace), Token);

        var actual = await CliAsync(["attach", "--workspace", "../link"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().StartWith($"Session session-1 on '{Workspace}'.");
    }

    [Fact]
    public async Task Attach_Should_NotTakeTheSessionOfAWorkspace_WhosePathDiffersOnlyInItsCase()
    {
        var (upper, lower) = await TestDirectory.CreateTwinsAsync(Path.Combine(Root, "twins"), Token);

        await Other.OpenSessionAsync(new(upper), Token);

        var actual = await CliAsync(["attach", "--workspace", lower]);

        actual.ExitCode.Should().Be(CliCommandLine.Failed);
        actual.Error.Should().StartWith($"No session of the agent service is open on '{lower}'.");
    }

    [Fact]
    public async Task Attach_Should_FollowTheOnlySession_WhenTheWorkspaceHasNone()
    {
        var other = Directory.CreateDirectory(Path.Combine(Root, "other")).FullName;

        await Other.OpenSessionAsync(new(other), Token);

        var actual = await CliAsync(["attach"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().Be($"Session session-1 on '{other}'.{Environment.NewLine}The session session-1 has no run yet.{Environment.NewLine}");
    }

    [Fact]
    public async Task Attach_Should_SayWhichSessionsItCannotFind()
    {
        var noSession = await CliAsync(["attach"]);

        await Other.OpenSessionAsync(new(Directory.CreateDirectory(Path.Combine(Root, "first")).FullName), Token);
        await Other.OpenSessionAsync(new(Directory.CreateDirectory(Path.Combine(Root, "second")).FullName), Token);

        var severalSessions = await CliAsync(["attach"]);
        var unknownSession = await CliAsync(["attach", "--session", "session-9"]);
        var unknownWorkspace = await CliAsync(["attach", "--workspace", Path.Combine(Root, "third")]);

        noSession.Error.Should().StartWith($"No session of the agent service is open on '{Workspace}', and it has 0 open sessions.");
        severalSessions.Error.Should().StartWith($"No session of the agent service is open on '{Workspace}', and it has 2 open sessions. Name one");
        unknownSession.Error.Should().StartWith("The agent service has no open session 'session-9'.");
        unknownWorkspace.Error.Should().StartWith($"No session of the agent service is open on '{Path.Combine(Root, "third")}'.");
        new[] { noSession, severalSessions, unknownSession, unknownWorkspace }.Should().OnlyContain(outcome => outcome.ExitCode == CliCommandLine.Failed);
    }

    /// <summary>
    /// Waits until the run of a session asks for an approval.
    /// </summary>
    private async Task requestAsync(string session, string approval)
    {
        await foreach (var happened in Other.FollowAsync(session, 0, Token))
        {
            if (happened.Approval?.Id == approval)
            {
                return;
            }
        }

        throw new InvalidOperationException($"The events ended before the request {approval}.");
    }
}
