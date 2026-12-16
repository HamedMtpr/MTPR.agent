using MTPR.Agent.Hosting.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionEventLogTests : UnitTest
{
    private static readonly DateTimeOffset now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly SessionEventLog log = new(new FixedTimeProvider(now));

    [Fact]
    public void Append_Should_NumberTheEventsInTheirOrder_AndDateThem()
    {
        log.LastSequence.Should().Be(0);

        var first = started("run-1");
        var second = started("run-2");

        first.Should().Be(new RunStartedEvent(1, now, "run-1", first.Task, "tests"));
        second.Sequence.Should().Be(2);
        log.LastSequence.Should().Be(2);
    }

    [Theory]
    [InlineData(0, new long[] { 1, 2, 3 })]
    [InlineData(1, new long[] { 2, 3 })]
    [InlineData(3, new long[0])]
    [InlineData(-5, new long[] { 1, 2, 3 })]
    [InlineData(9, new long[0])]
    public void After_Should_GiveTheEventsAfterANumber(long sequence, long[] expected)
    {
        started("run-1");
        started("run-2");
        started("run-3");

        log.After(sequence).Select(found => found.Sequence).Should().Equal(expected);
    }

    [Fact]
    public async Task ReadAsync_Should_GiveTheEventsThatHappened_AndThenEveryNewOne()
    {
        started("run-1");
        started("run-2");

        List<long> read = [];
        var reading = Task.Run(
            async () =>
            {
                await foreach (var found in log.ReadAsync(1, Token))
                {
                    read.Add(found.Sequence);

                    if (found.Sequence == 4)
                    {
                        break;
                    }
                }
            },
            Token);

        // The reader has what happened before it started, and waits for more.
        await waitUntilAsync(() => read.Count == 1);
        started("run-3");
        started("run-4");
        await reading.WaitAsync(TimeSpan.FromSeconds(30), Token);

        read.Should().Equal(2, 3, 4);
    }

    [Fact]
    public async Task ReadAsync_Should_EndWhenItIsCancelled()
    {
        started("run-1");

        using CancellationTokenSource stopping = new();
        List<long> read = [];
        var reading = Task.Run(
            async () =>
            {
                await foreach (var found in log.ReadAsync(0, stopping.Token))
                {
                    read.Add(found.Sequence);
                }
            },
            Token);

        await waitUntilAsync(() => read.Count == 1);
        await stopping.CancelAsync();

        var act = () => reading.WaitAsync(TimeSpan.FromSeconds(30), Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        read.Should().Equal(1);
    }

    [Fact]
    public async Task ReadAsync_Should_GiveTheEventsThatAreLeft_AndEnd_WhenTheLogIsComplete()
    {
        started("run-1");

        List<long> read = [];
        var reading = Task.Run(
            async () =>
            {
                await foreach (var found in log.ReadAsync(0, Token))
                {
                    read.Add(found.Sequence);
                }
            },
            Token);

        // The reader waits for more until the log is complete, and misses nothing that happened before.
        await waitUntilAsync(() => read.Count == 1);
        started("run-2");
        log.Complete();
        await reading.WaitAsync(TimeSpan.FromSeconds(30), Token);

        read.Should().Equal(1, 2);

        // A reader of a complete log gets its events and ends at once.
        (await log.ReadAsync(1, Token).ToListAsync(Token)).Select(found => found.Sequence).Should().Equal(2);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task waitUntilAsync(Func<bool> condition)
    {
        while (!condition())
        {
            await Task.Delay(10, Token);
        }
    }

    private RunStartedEvent started(string run) =>
        log.Append((sequence, time) => new RunStartedEvent(sequence, time, run, SessionTask.Coding("Greet Ada."), "tests"));
}
