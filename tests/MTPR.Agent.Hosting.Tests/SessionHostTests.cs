using MTPR.Agent.Hosting.Tests.TestDoubles;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionHostTests : HostingTest
{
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

    private SessionOptions optionsFor(string workspace) => new() { Workspace = workspace, Settings = ReadOnlySettings() };
}
