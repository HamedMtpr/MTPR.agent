using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class FollowedSessionTests : UnitTest
{
    [Fact]
    public void Session_Should_KnowTheRunThatWorks_BeforeItsEventsCome()
    {
        var idle = sessionOf(active: null);
        var busy = sessionOf("run-2", ended("run-1"), working("run-2"));

        idle.Id.Should().Be("session-1");
        idle.ActiveRun.Should().BeNull();
        idle.IsRunning.Should().BeFalse();
        busy.ActiveRun.Should().Be("run-2");
        (busy.IsRunning, busy.IsStopping, busy.IsLeft).Should().Be((true, false, false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("run-3")]
    public void Events_Should_ChangeNothing_WhenTheyTellAboutRunsThatEndedBefore(string? active)
    {
        RunInfo[] earlier = [ended("run-1"), ended("run-2")];
        var session = sessionOf(active, active is null ? earlier : [.. earlier, working(active)]);

        foreach (var run in earlier)
        {
            session.Begin(run.Id);
            session.ActiveRun.Should().Be(active);

            session.End(run.Id).Should().BeFalse();
            session.ActiveRun.Should().Be(active);
        }
    }

    [Fact]
    public void Events_Should_TellWhichRunWorks_AfterTheOneThatTheServiceNamed()
    {
        var session = sessionOf("run-1", working("run-1"));

        // The start of the run that the service named comes with the events as well, and is no news.
        session.Begin("run-1");
        session.ActiveRun.Should().Be("run-1");

        session.End("run-1").Should().BeTrue();
        session.IsRunning.Should().BeFalse();

        session.Begin("run-2");
        session.ActiveRun.Should().Be("run-2");

        session.End("run-2").Should().BeTrue();

        // A run ends once. Whatever is told about its start afterwards does not let it work again.
        session.Begin("run-2");
        session.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void Send_Should_CountAsARunThatWorks_UntilTheServiceAnswered()
    {
        var session = sessionOf(active: null, ended("run-1"));

        session.Send();

        session.IsRunning.Should().BeTrue();
        session.ActiveRun.Should().BeNull();

        // The chat still reads what happened before, and that says nothing about the message.
        session.Begin("run-1");
        session.End("run-1");

        session.IsRunning.Should().BeTrue();

        session.Receive("run-2");

        session.ActiveRun.Should().Be("run-2");

        session.End("run-2");

        session.IsRunning.Should().BeFalse();

        // The service refused the next one, or it did not arrive.
        session.Send();
        session.Receive(null);

        session.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void Receive_Should_LetNoRunWorkAgain_ThatEndedBeforeItsAnswerCame()
    {
        var session = sessionOf(active: null);

        session.Send();
        session.Begin("run-1");
        session.End("run-1").Should().BeTrue();

        // The run is over, and the message still counts as one that is on its way.
        session.IsRunning.Should().BeTrue();

        session.Receive("run-1");

        session.IsRunning.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Receive_Should_NameTheRunThatWorks_WhenTheEventsOfAnEarlierOneComeLater(bool begun)
    {
        var session = sessionOf(active: null);

        // Another client was faster with run-1, which ended before the message arrived. The events are slower than the answer.
        session.Send();

        if (begun)
        {
            session.Begin("run-1");
        }

        session.Receive("run-2");

        if (!begun)
        {
            session.Begin("run-1");
        }

        session.ActiveRun.Should().Be("run-2");
        session.End("run-1").Should().BeFalse();
        session.ActiveRun.Should().Be("run-2");
    }

    [Fact]
    public void Stop_Should_HoldForTheRunThatWorks_AndForNoOtherOne()
    {
        var session = sessionOf("run-1", working("run-1"));

        session.Stop();

        (session.IsRunning, session.IsStopping).Should().Be((true, true));

        session.End("run-1");

        session.IsStopping.Should().BeFalse();

        session.Begin("run-2");

        (session.IsRunning, session.IsStopping).Should().Be((true, false));

        session.Stop();

        // The answer about the first run says nothing about the second.
        session.Resume("run-1").Should().BeFalse();
        session.IsStopping.Should().BeTrue();
        session.Resume("run-2").Should().BeTrue();
        session.IsStopping.Should().BeFalse();
        session.ActiveRun.Should().Be("run-2");
    }

    [Fact]
    public void Asks_Should_BeTrueOnlyForARequestThatWaitsForAnAnswer()
    {
        FollowedSession session = new(new("session-1", "sample", "run-1", LastSequence: 5, [working("run-1", waiting: "run-1-approval-2")]));

        session.Asks(requested("run-1-approval-1", sequence: 3)).Should().BeFalse();
        session.Asks(requested("run-1-approval-2", sequence: 5)).Should().BeTrue();

        // The run asked again after the service described the session.
        session.Asks(requested("run-1-approval-3", sequence: 8)).Should().BeTrue();

        // A run that ended waits for nothing.
        session.End("run-1");

        session.Asks(requested("run-1-approval-3", sequence: 8)).Should().BeFalse();
    }

    [Fact]
    public void Leave_Should_LetNothingWorkAnyMore_WhateverStillComes()
    {
        var session = sessionOf("run-1", working("run-1"));

        session.Stop();
        session.Leave();

        (session.IsLeft, session.IsRunning, session.IsStopping).Should().Be((true, false, false));
        session.End("run-1").Should().BeFalse();
        session.Resume("run-1").Should().BeFalse();

        session.Begin("run-2");
        session.Receive("run-3");

        session.ActiveRun.Should().BeNull();
        session.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void Leave_Should_ForgetTheMessageThatIsOnItsWay()
    {
        var session = sessionOf(active: null);

        session.Send();
        session.Leave();

        session.IsRunning.Should().BeFalse();
    }

    private static FollowedSession sessionOf(string? active, params RunInfo[] runs) => new(new("session-1", "sample", active, LastSequence: 0, runs));

    private static RunInfo ended(string run) => working(run) with { State = "ended", Result = new("succeeded", "The sample greets people.", 1, null) };

    private static RunInfo working(string run, params string[] waiting) =>
        new(
            run,
            "session-1",
            new("coding", Events.Question, "general", string.Empty, string.Empty),
            "console",
            Events.Moment,
            "running",
            Result: null,
            [.. waiting.Select(id => Events.Requested(id).Approval!)]);

    private static ServiceEvent requested(string id, long sequence) => Events.Requested(id) with { Sequence = sequence };
}
