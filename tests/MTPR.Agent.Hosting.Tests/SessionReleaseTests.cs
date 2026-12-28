using System.Text.Json.Nodes;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Hosting.Tests.TestDoubles;

namespace MTPR.Agent.Hosting.Tests;

/// <summary>
/// Whoever opened a session gives it up when he does not need it any more. Others can use it by then, and at that very moment.
/// </summary>
public sealed class SessionReleaseTests : HostingTest
{
    private const string client = "tests";
    private const string answer = "The sample greets people.";

    private static readonly TimeSpan longestRun = TimeSpan.FromMinutes(2);

    [Fact]
    public async Task Release_Should_CloseASessionThatNobodyUsed_AndFreeItsWorkspace()
    {
        await using SessionHost host = new();
        var session = open(host);
        var reading = session.ReadEventsAsync(0, Token).ToListAsync(Token).AsTask();

        host.Release(session.Id).Should().BeTrue();

        // Nothing happens in a closed session any more, so whoever reads its events comes to their end.
        (await reading.WaitAsync(longestRun, Token)).Should().BeEmpty();
        host.Sessions.Should().BeEmpty();
        host.FindByWorkspace(Workspace).Should().BeNull();
        open(host).Id.Should().Be("session-2");

        // Another client can still have the session. It is told that the session is closed, so nothing that it does gets lost without a word.
        Action[] late = [() => start(session), () => session.ChangeSettings(limitOf(7)), () => session.UpdateSettings(limitOf(7))];

        foreach (var act in late)
        {
            act.Should().Throw<HostingException>().WithMessage("The session 'session-1' is closed.").Which.Problem.Should().Be(HostingProblem.Conflict);
        }

        session.Runs.Should().BeEmpty();
        session.OwnSettings.Should().BeEmpty();
    }

    [Fact]
    public async Task Release_Should_KnowOnlyTheSessionsThatAreOpen()
    {
        await using SessionHost host = new();
        var session = open(host);

        host.Release("session-9").Should().BeNull();
        host.Sessions.Should().Equal(session);
        host.Release(session.Id).Should().BeTrue();
        host.Release(session.Id).Should().BeNull();
    }

    [Fact]
    public async Task Release_Should_LeaveASessionOpen_InWhichARunWorks_AndAlsoAfterItsEnd()
    {
        TaskCompletionSource called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using SessionHost host = new();
        var session = open(host);
        var run = session.Start(SessionTask.Message("What does the sample do?"), new ScriptedModel(heldAnswer(called, release)), client);

        host.Release(session.Id).Should().BeFalse();

        host.Sessions.Should().Equal(session);
        session.ActiveRun.Should().BeSameAs(run);
        release.SetResult();
        (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);

        // What was said would be lost with the session, so the session waits for the next message.
        host.Release(session.Id).Should().BeFalse();

        var next = session.Start(SessionTask.Message("In which language?"), new ScriptedModel("In English."), client);

        next.Message.Should().Be(new SessionMessage(1, 2));
        (await next.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
    }

    [Fact]
    public async Task Release_Should_LeaveASessionOpen_ThatHasSettingsOfItsOwn()
    {
        await using SessionHost host = new();
        var session = open(host);

        session.UpdateSettings(limitOf(7));

        host.Release(session.Id).Should().BeFalse();
        host.Sessions.Should().Equal(session);
        session.OwnSettings.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":7}}""");

        // With the settings of its host again, the session has nothing that could be lost.
        session.UpdateSettings(limitOf(null));

        host.Release(session.Id).Should().BeTrue();
    }

    [Fact]
    public async Task Release_Should_WaitForARunThatIsStarting_AndLetNobodyElseWait()
    {
        TaskCompletionSource starting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();

        // The host reads the clock while it starts a run, before the run is one of the session.
        ObservedTimeProvider clock = new(() =>
        {
            starting.TrySetResult();
            release.Wait(Token);
        });
        await using SessionHost host = new(new() { TimeProvider = clock });
        var session = open(host);
        bool? closed = null;
        Thread releasing = new(() => closed = host.Release(session.Id));

        var running = atOnce(() => start(session));

        await starting.Task.WaitAsync(longestRun, Token);
        releasing.Start();
        SpinWait.SpinUntil(() => releasing.ThreadState is ThreadState.WaitSleepJoin or ThreadState.Stopped, longestRun).Should().BeTrue();

        (await atOnce(() => host.Find(session.Id)).WaitAsync(longestRun, Token)).Should().BeSameAs(session);

        release.Set();
        releasing.Join(longestRun).Should().BeTrue();

        // The run was there first.
        closed.Should().BeFalse();
        host.Sessions.Should().Equal(session);
        (await (await running).Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Release_Should_EitherCloseASession_OrLetItBeUsed_WhenBothHappenAtOnce(bool changesSettings)
    {
        const int rounds = 80;
        await using SessionHost host = new();
        var settings = ReadOnlySettings();

        for (var round = 1; round <= rounds; round++)
        {
            var arrived = 0;
            var lead = 4 * round;
            var session = host.Open(new() { Workspace = Workspace, Settings = settings });
            var working = atOnce(() =>
            {
                meet();

                return use(session);
            });
            var releasing = atOnce(() =>
            {
                // The other side has more to do before it comes to the gate of the session. It gets a lead of a few microseconds, a little more
                // in every round, so the two meet there in some of the rounds on a slow machine as well as on a fast one.
                meet();
                Thread.SpinWait(lead);

                return host.Release(session.Id);
            });

            var used = await working;

            // One of them came first: a session that somebody uses stays open, and one that is closed takes nobody any more.
            (await releasing).Should().Be(!used, "one of them came first in round {0}", round);
            host.Find(session.Id).Should().Be(used ? session : null);

            foreach (var run in session.Runs)
            {
                (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
            }

            // The next round needs the workspace.
            (await host.CloseAsync(session.Id)).Should().Be(used);

            // A thread that sleeps until the other one is there wakes up far too late to meet it.
            void meet()
            {
                Interlocked.Increment(ref arrived);

                while (Volatile.Read(ref arrived) < 2)
                {
                    Thread.SpinWait(1);
                }
            }
        }

        bool use(Session session)
        {
            try
            {
                if (changesSettings)
                {
                    session.UpdateSettings(limitOf(7));
                }
                else
                {
                    start(session);
                }

                return true;
            }
            catch (HostingException refused)
            {
                refused.Problem.Should().Be(HostingProblem.Conflict);

                return false;
            }
        }
    }

    [Fact]
    public async Task Release_Should_LeaveTheEndOfTheEvents_ToWhoeverClosesTheSessionAlready()
    {
        TaskCompletionSource called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using SessionHost host = new();
        var session = open(host);
        var reading = session.ReadEventsAsync(0, Token).ToListAsync(Token).AsTask();

        session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(heldAnswer(called, release)), client);
        await called.Task.WaitAsync(longestRun, Token);

        var closing = host.CloseAsync(session.Id);

        // The session is not open any more. Whoever found it a moment before learns the same, and the run still has its end to report.
        host.Release(session.Id).Should().BeNull();
        session.CloseIfUnused().Should().BeTrue();

        release.SetResult();

        (await closing.WaitAsync(longestRun, Token)).Should().BeTrue();
        (await reading.WaitAsync(longestRun, Token))[^1].Should().BeOfType<RunEndedEvent>().Which.Result.Status.Should().Be(AgentStatus.Cancelled);
    }

    private static JsonObject limitOf(int? calls) => new() { ["limits"] = new JsonObject { ["maxToolCalls"] = calls } };

    private static SessionRun start(Session session) => session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

    private static Task<T> atOnce<T>(Func<T> act) => Task.Factory.StartNew(act, Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>
    /// Creates a step of a model that holds its answer back until the test releases it, as a build that takes a while holds back
    /// the end of a run that was stopped.
    /// </summary>
    private static Func<CancellationToken, Task<LanguageModelResponse>> heldAnswer(TaskCompletionSource called, TaskCompletionSource release) =>
        async cancellationToken =>
        {
            called.TrySetResult();
            await release.Task;
            cancellationToken.ThrowIfCancellationRequested();

            return new(answer, FinishReason.Stop, new TokenUsage(10, 5));
        };

    private Session open(SessionHost host) => host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
}
