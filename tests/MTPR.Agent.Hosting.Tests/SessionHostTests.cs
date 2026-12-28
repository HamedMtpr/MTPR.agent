using System.Text.Json.Nodes;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Hosting.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionHostTests : HostingTest
{
    private static readonly TimeSpan longest = TimeSpan.FromMinutes(2);

    [Fact]
    public void Options_Should_WaitTenMinutesForAnAnswer_ByDefault()
    {
        SessionHostOptions actual = new();

        SessionHostOptions.DefaultApprovalTimeout.Should().Be(TimeSpan.FromMinutes(10));
        actual.ApprovalTimeout.Should().Be(SessionHostOptions.DefaultApprovalTimeout);
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void Host_Should_RefuseATimeForAnAnswerThatIsNotPositive(int milliseconds)
    {
        var act = () => new SessionHost(new() { ApprovalTimeout = TimeSpan.FromMilliseconds(milliseconds) });

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("options");
    }

    [Fact]
    public async Task Host_Should_AcceptAnAnswerThatIsWaitedForWithoutEnd()
    {
        await using SessionHost host = new(new() { ApprovalTimeout = Timeout.InfiniteTimeSpan });

        host.Sessions.Should().BeEmpty();
    }

    [Fact]
    public async Task Open_Should_OpenOneSessionForAWorkspace()
    {
        await using SessionHost host = new();
        var other = create("other");

        var first = host.Open(optionsFor(Workspace));
        var second = host.Open(optionsFor(other));

        first.Id.Should().Be("session-1");
        first.Workspace.Should().Be(Path.GetFullPath(Workspace));
        first.ActiveRun.Should().BeNull();
        first.Runs.Should().BeEmpty();
        first.LastSequence.Should().Be(0);
        first.EventsAfter(0).Should().BeEmpty();
        second.Id.Should().Be("session-2");
        host.Sessions.Should().Equal(first, second);
        host.Find("session-2").Should().BeSameAs(second);
        host.Find("session-9").Should().BeNull();

        // Two sessions in one workspace would change the same files.
        var again = () => host.Open(optionsFor(Workspace));

        again.Should().Throw<HostingException>().WithMessage($"The workspace '{Path.GetFullPath(Workspace)}' is open in the session 'session-1'.")
            .Which.Problem.Should().Be(HostingProblem.Conflict);
    }

    [Fact]
    public async Task Host_Should_KnowAWorkspace_WhateverPathLeadsToIt()
    {
        await using SessionHost host = new();
        var link = Path.Combine(Root, "link");
        await DirectoryLink.CreateAsync(link, Workspace, Token);
        var session = host.Open(optionsFor(Workspace));
        string[] paths =
        [
            Workspace,
            Workspace + Path.DirectorySeparatorChar,
            Path.Combine(Workspace, "."),
            Path.Combine(Root, "other", "..", "workspace"),
            link,
        ];

        foreach (var path in paths)
        {
            var again = () => host.Open(optionsFor(path));

            again.Should().Throw<HostingException>(path).Which.Message.Should().EndWith("is open in the session 'session-1'.");
            host.OpenOrJoin(optionsFor(path)).Should().Be((session, false), path);
            host.FindByWorkspace(path).Should().BeSameAs(session, path);
        }

        host.Sessions.Should().Equal(session);
        host.FindByWorkspace(Root).Should().BeNull();
        host.FindByWorkspace(Path.Combine(Root, "missing")).Should().BeNull();
    }

    [Fact]
    public async Task Host_Should_FollowTheFileSystem_ForAPathInAnotherCase()
    {
        await using SessionHost host = new();
        var session = host.Open(optionsFor(Workspace));
        var other = Path.Combine(Root, "WORKSPACE");

        // The path leads to the workspace where the file system finds the directory by it. Elsewhere no directory has the path.
        (host.FindByWorkspace(other) == session).Should().Be(Directory.Exists(other));
    }

    [Fact]
    public async Task Host_Should_TellTwoWorkspacesApart_WhosePathsDifferOnlyInTheirCase()
    {
        await using SessionHost host = new();
        var (upper, lower) = await TestDirectory.CreateTwinsAsync(Path.Combine(Root, "twins"), Token);

        var first = host.Open(optionsFor(upper));
        var second = host.Open(optionsFor(lower));
        first.ChangeSettings(new() { ["limits"] = new JsonObject { ["maxToolCalls"] = 7 } });

        first.Workspace.Should().Be(upper);
        second.Workspace.Should().Be(lower);
        host.OpenOrJoin(optionsFor(upper)).Should().Be((first, false));
        host.OpenOrJoin(optionsFor(lower)).Should().Be((second, false));
        host.FindByWorkspace(upper).Should().BeSameAs(first);
        host.FindByWorkspace(lower).Should().BeSameAs(second);
        second.OwnSettings.Should().BeEmpty();
    }

    [Fact]
    public async Task Host_Should_FollowALink_ThatLeadsElsewhereSinceTheSessionWasOpened()
    {
        await using SessionHost host = new();
        var before = create("before");
        var link = Path.Combine(Root, "link");
        await DirectoryLink.CreateAsync(link, before, Token);
        var session = host.Open(optionsFor(link));

        DirectoryLink.Delete(link);
        await DirectoryLink.CreateAsync(link, Workspace, Token);

        // The runs of the session work where the link leads now, so the directory before has no session any more.
        host.FindByWorkspace(link).Should().BeSameAs(session);
        host.FindByWorkspace(before).Should().BeNull();
        host.OpenOrJoin(optionsFor(before)).Opened.Should().BeTrue();
    }

    [Fact]
    public async Task OpenOrJoin_Should_OpenOneSession_ForEverybodyWhoAsksAtTheSameTime()
    {
        const int clients = 8;
        await using SessionHost host = new();
        using Barrier start = new(clients);
        var asking = Enumerable.Range(0, clients).Select(_ => Task.Factory.StartNew(ask, Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));

        var answers = await Task.WhenAll(asking);

        var session = host.Sessions.Should().ContainSingle().Subject;
        answers.Should().OnlyContain(answer => answer.Session == session).And.ContainSingle(answer => answer.Opened);

        (Session Session, bool Opened) ask()
        {
            var options = optionsFor(Workspace);

            start.SignalAndWait(Token);

            return host.OpenOrJoin(options);
        }
    }

    [Fact]
    public async Task Open_Should_RefuseAWorkspaceThatDoesNotExist()
    {
        await using SessionHost host = new();
        var missing = Path.Combine(Root, "missing");

        assertRefused(host, missing, $"The workspace '{missing}' does not exist.");
    }

    [Theory]
    [InlineData("gone")]
    [InlineData("gone/project")]
    public async Task Open_Should_SayWhereALinkLeads_When_NoDirectoryIsThere(string name)
    {
        await using SessionHost host = new();
        var target = Path.GetFullPath(Path.Combine(Root, name));
        var link = Path.Combine(Root, "link");
        var below = Path.Combine(link, "src");
        await DirectoryLink.CreateAsync(link, target, Token);

        try
        {
            assertRefused(host, link, $"The workspace '{link}' is a link to '{target}', where no directory exists.");
            assertRefused(host, below, $"The workspace '{below}' does not exist.");
        }
        finally
        {
            DirectoryLink.Delete(link);
        }
    }

    [Fact]
    public async Task Open_Should_SayWhy_When_TheLinksOfAWorkspaceLeadInACircle()
    {
        await using SessionHost host = new();
        var first = Path.Combine(Root, "first");
        var second = Path.Combine(Root, "second");
        await DirectoryLink.CreateAsync(first, second, Token);
        await DirectoryLink.CreateAsync(second, first, Token);

        try
        {
            assertRefused(host, first, $"The workspace '{first}' cannot be opened. *").InnerException.Should().BeAssignableTo<IOException>();
        }
        finally
        {
            DirectoryLink.Delete(first);
            DirectoryLink.Delete(second);
        }
    }

    [Fact]
    public async Task Host_Should_FindASession_WhoseWorkspaceIsGone()
    {
        await using SessionHost host = new();
        var target = create("target");
        var link = Path.Combine(Root, "link");
        await DirectoryLink.CreateAsync(link, target, Token);
        var session = host.Open(optionsFor(link));

        Directory.Delete(target);

        try
        {
            // Whoever wants to close the session finds it by the path that it was opened with.
            host.FindByWorkspace(link).Should().BeSameAs(session);
            (await host.CloseAsync(session.Id)).Should().BeTrue();
        }
        finally
        {
            DirectoryLink.Delete(link);
        }
    }

    [Fact]
    public async Task Host_Should_KnowAWorkspaceOnAShare_ThroughALink()
    {
        await using SessionHost host = new();
        var share = TestDirectory.OnShare(Root);
        await DirectoryLink.CreateAsync(Path.Combine(Root, "link"), Workspace, Token);

        var session = host.Open(optionsFor(Path.Combine(share, "link")));

        foreach (var path in (string[])[Path.Combine(share, "link"), Path.Combine(share, "workspace")])
        {
            host.OpenOrJoin(optionsFor(path)).Should().Be((session, false), path);
            host.FindByWorkspace(path).Should().BeSameAs(session, path);
        }

        // The drive behind the share is another place, like every directory that a machine shows under two names of drives.
        host.FindByWorkspace(Workspace).Should().BeNull();
    }

    [Fact]
    public async Task Open_Should_NeedAWorkspaceAndSettings()
    {
        await using SessionHost host = new();

        var withoutOptions = () => host.Open(null!);
        var withoutWorkspace = () => host.Open(new() { Workspace = " ", Settings = ReadOnlySettings() });
        var withoutSettings = () => host.Open(new() { Workspace = Workspace, Settings = null! });
        var withoutPath = () => host.FindByWorkspace(" ");

        withoutOptions.Should().Throw<ArgumentNullException>();
        withoutWorkspace.Should().Throw<ArgumentException>();
        withoutSettings.Should().Throw<ArgumentNullException>();
        withoutPath.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task CloseAsync_Should_CloseTheSession_AndFreeItsWorkspace()
    {
        await using SessionHost host = new();
        var session = host.Open(optionsFor(Workspace));

        (await host.CloseAsync(session.Id)).Should().BeTrue();
        (await host.CloseAsync(session.Id)).Should().BeFalse();

        // No event follows in a closed session, so a reader of its events ends after the last one.
        (await session.ReadEventsAsync(0, Token).ToListAsync(Token)).Should().BeEmpty();
        host.Sessions.Should().BeEmpty();
        host.Find(session.Id).Should().BeNull();
        host.Open(optionsFor(Workspace)).Id.Should().Be("session-2");

        // Nothing works in the session any more, so it does not take what would get lost without a word either.
        Action[] late =
        [
            () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(), "tests"),
            () => session.ChangeSettings([]),
            () => session.UpdateSettings([]),
        ];

        foreach (var act in late)
        {
            act.Should().Throw<HostingException>().WithMessage("The session 'session-1' is closed.").Which.Problem.Should().Be(HostingProblem.Conflict);
        }
    }

    [Fact]
    public async Task DisposeAsync_Should_CloseEverySession()
    {
        SessionHost host = new();
        var session = host.Open(optionsFor(Workspace));

        await host.DisposeAsync();

        host.Sessions.Should().BeEmpty();
        (await session.ReadEventsAsync(0, Token).ToListAsync(Token)).Should().BeEmpty();

        var start = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(), "tests");

        start.Should().Throw<HostingException>().WithMessage("The session 'session-1' is closed.");
    }

    [Fact]
    public async Task CloseAsync_Should_KeepTheWorkspace_UntilTheRunOfTheSessionEnded()
    {
        await using SessionHost host = new();
        var (session, called, release) = startHeldRun(host);

        await called.Task.WaitAsync(longest, Token);

        var closing = host.CloseAsync(session.Id);

        // The stopped run ends at its next step, which the model holds back. Until then a second session would change the same files,
        // and the session that is being closed takes nobody any more.
        Action[] again = [() => host.Open(optionsFor(Workspace)), () => host.OpenOrJoin(optionsFor(Workspace))];

        foreach (var act in again)
        {
            act.Should().Throw<HostingException>()
                .WithMessage($"The workspace '{Path.GetFullPath(Workspace)}' is still used by the session 'session-1', which is being closed.*")
                .Which.Problem.Should().Be(HostingProblem.Conflict);
        }

        host.Sessions.Should().BeEmpty();
        host.Find(session.Id).Should().BeNull();
        host.FindByWorkspace(Workspace).Should().BeNull();
        closing.IsCompleted.Should().BeFalse();

        release.SetResult();

        (await closing.WaitAsync(longest, Token)).Should().BeTrue();
        session.Runs.Single().Result!.Status.Should().Be(AgentStatus.Cancelled);
        host.Open(optionsFor(Workspace)).Id.Should().Be("session-2");
    }

    [Fact]
    public async Task DisposeAsync_Should_WaitForTheSessionsThatAreBeingClosed_AndOpenNoSessionAnyMore()
    {
        SessionHost host = new();
        var (session, called, release) = startHeldRun(host);
        var other = create("other");

        await called.Task.WaitAsync(longest, Token);

        var closing = host.CloseAsync(session.Id);
        var disposing = host.DisposeAsync().AsTask();
        var open = () => host.Open(optionsFor(other));

        open.Should().Throw<HostingException>().WithMessage("The session host is closed, so it opens no session any more.")
            .Which.Problem.Should().Be(HostingProblem.Conflict);
        disposing.IsCompleted.Should().BeFalse("the run of the session that is being closed has not ended");

        release.SetResult();

        await disposing.WaitAsync(longest, Token);
        (await closing.WaitAsync(longest, Token)).Should().BeTrue();
        session.Runs.Single().Result!.Status.Should().Be(AgentStatus.Cancelled);
        session.EventsAfter(0)[^1].Should().BeOfType<RunEndedEvent>();
    }

    private string create(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

    private SessionOptions optionsFor(string workspace) => new() { Workspace = workspace, Settings = ReadOnlySettings() };

    // No way to open a session takes the workspace, and nobody finds one that is not open.
    private HostingException assertRefused(SessionHost host, string workspace, string message)
    {
        var open = () => host.Open(optionsFor(workspace));
        var join = () => host.OpenOrJoin(optionsFor(workspace));

        join.Should().Throw<HostingException>().WithMessage(message).Which.Problem.Should().Be(HostingProblem.Invalid);
        host.FindByWorkspace(workspace).Should().BeNull();

        var refused = open.Should().Throw<HostingException>().WithMessage(message).Which;

        refused.Problem.Should().Be(HostingProblem.Invalid);

        return refused;
    }

    /// <summary>
    /// Opens a session on the workspace and starts a run whose model holds its answer back until the test releases it,
    /// as a build that takes a while holds back the end of a run that was stopped.
    /// </summary>
    private (Session Session, TaskCompletionSource Called, TaskCompletionSource Release) startHeldRun(SessionHost host)
    {
        TaskCompletionSource called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<CancellationToken, Task<LanguageModelResponse>> held = async cancellationToken =>
        {
            called.TrySetResult();
            await release.Task;
            cancellationToken.ThrowIfCancellationRequested();

            throw new InvalidOperationException("The run was not stopped.");
        };
        var session = host.Open(optionsFor(Workspace));

        session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(held), "tests");

        return (session, called, release);
    }
}
