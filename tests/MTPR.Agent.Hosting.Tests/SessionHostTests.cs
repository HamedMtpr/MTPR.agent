using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Hosting.Tests.TestDoubles;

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
        var other = Directory.CreateDirectory(Path.Combine(Root, "other")).FullName;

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

        // Two sessions in one workspace would change the same files, however the path of the workspace is written.
        var again = () => host.Open(optionsFor(Workspace + Path.DirectorySeparatorChar));

        again.Should().Throw<HostingException>().WithMessage($"The workspace '{Path.GetFullPath(Workspace)}' is open in the session 'session-1'.")
            .Which.Problem.Should().Be(HostingProblem.Conflict);
    }

    [Fact]
    public async Task Open_Should_RefuseAWorkspaceThatDoesNotExist()
    {
        await using SessionHost host = new();
        var missing = Path.Combine(Root, "missing");

        var act = () => host.Open(optionsFor(missing));

        act.Should().Throw<HostingException>().WithMessage($"The workspace '{missing}' does not exist.").Which.Problem.Should().Be(HostingProblem.Invalid);
    }

    [Fact]
    public async Task Open_Should_NeedAWorkspaceAndSettings()
    {
        await using SessionHost host = new();

        var withoutOptions = () => host.Open(null!);
        var withoutWorkspace = () => host.Open(new() { Workspace = " ", Settings = ReadOnlySettings() });
        var withoutSettings = () => host.Open(new() { Workspace = Workspace, Settings = null! });

        withoutOptions.Should().Throw<ArgumentNullException>();
        withoutWorkspace.Should().Throw<ArgumentException>();
        withoutSettings.Should().Throw<ArgumentNullException>();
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

        var start = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(), "tests");

        start.Should().Throw<HostingException>().WithMessage("The session 'session-1' is closed.").Which.Problem.Should().Be(HostingProblem.Conflict);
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

        // The stopped run ends at its next step, which the model holds back. Until then a second session would change the same files.
        var again = () => host.Open(optionsFor(Workspace));

        again.Should().Throw<HostingException>()
            .WithMessage($"The workspace '{Path.GetFullPath(Workspace)}' is still used by the session 'session-1', which is being closed.*")
            .Which.Problem.Should().Be(HostingProblem.Conflict);
        host.Sessions.Should().BeEmpty();
        host.Find(session.Id).Should().BeNull();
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
        var other = Directory.CreateDirectory(Path.Combine(Root, "other")).FullName;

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

    private SessionOptions optionsFor(string workspace) => new() { Workspace = workspace, Settings = ReadOnlySettings() };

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
