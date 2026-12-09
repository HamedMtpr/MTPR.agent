using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Resilience;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Resilience;

public sealed class ResilientLanguageModelTests : UnitTest
{
    private static readonly LanguageModelRequest request = new("m", [new(ChatRole.User, "task")]);
    private static readonly LanguageModelResponse response = new("answer", FinishReason.Stop, new TokenUsage(1, 1));

    private readonly SpyAgentLogger logger = new();
    private readonly RecordingDelayTimeProvider clock = new();

    [Fact]
    public async Task CompleteAsync_Should_ReturnTheAnswer_When_TheFirstAttemptSucceeds()
    {
        var inner = new SequencedLanguageModel(response);

        var actual = await create(inner).CompleteAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(response);
        inner.Calls.Should().Be(1);
        clock.Delays.Should().BeEmpty();
        logger.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task CompleteAsync_Should_TryAgainWithADoublingWait_When_TheCallFailsForAPassingReason()
    {
        var inner = new SequencedLanguageModel(
            new LanguageModelException("GapGPT request failed with status 503.", 503),
            new TaskCanceledException("The request timed out."),
            new HttpRequestException("The connection was reset."),
            response);

        var actual = await create(inner).CompleteAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(response);
        inner.Calls.Should().Be(4);
        clock.Delays.Should().Equal(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4));
        logger.Events.Select(agentEvent => agentEvent.Kind).Should().AllBeEquivalentTo(AgentEventKind.ModelRetried);
        logger.Events.Select(agentEvent => agentEvent.Message).Should().Equal(
            "Attempt 1 of the model call failed: GapGPT request failed with status 503. The call is tried again in 1 seconds.",
            "Attempt 2 of the model call failed: The call did not finish in time. The call is tried again in 2 seconds.",
            "Attempt 3 of the model call failed: The connection was reset. The call is tried again in 4 seconds.");
    }

    [Fact]
    public async Task CompleteAsync_Should_PassTheLastFailureOn_When_EveryAttemptFails()
    {
        var last = new LanguageModelException("GapGPT request failed with status 502.", 502);
        var inner = new SequencedLanguageModel(new LanguageModelException("GapGPT request failed with status 500.", 500), last);

        var act = () => create(inner, new RetryOptions(maxAttempts: 2)).CompleteAsync(request, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<LanguageModelException>()).Which.Should().BeSameAs(last);
        inner.Calls.Should().Be(2);
        clock.Delays.Should().Equal(TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(404)]
    public async Task CompleteAsync_Should_PassTheFailureOnAtOnce_When_ItWillHappenAgain(int statusCode)
    {
        var inner = new SequencedLanguageModel(new LanguageModelException("rejected", statusCode), response);

        var act = () => create(inner).CompleteAsync(request, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(statusCode);
        inner.Calls.Should().Be(1);
        clock.Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task CompleteAsync_Should_PassAnUnexpectedFailureOnAtOnce()
    {
        var failure = new InvalidOperationException("The model is not configured.");
        var inner = new SequencedLanguageModel(failure, response);

        var act = () => create(inner).CompleteAsync(request, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        inner.Calls.Should().Be(1);
    }

    [Fact]
    public async Task CompleteAsync_Should_WaitAsLongAsTheProviderAsks()
    {
        var inner = new SequencedLanguageModel(
            new LanguageModelException("GapGPT request failed with status 429.", 429, TimeSpan.FromSeconds(12)),
            response);

        var actual = await create(inner).CompleteAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(response);
        clock.Delays.Should().Equal(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public async Task CompleteAsync_Should_NotAskAgain_When_TheProviderAsksForMorePatienceThanTheHostHas()
    {
        var failure = new LanguageModelException("GapGPT request failed with status 429.", 429, TimeSpan.FromMinutes(10));
        var inner = new SequencedLanguageModel(failure, response);

        var act = () => create(inner).CompleteAsync(request, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<LanguageModelException>()).Which.Should().BeSameAs(failure);
        inner.Calls.Should().Be(1);
        clock.Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task CompleteAsync_Should_ReportACallThatNeverFinishedInTime_AsAFailedCall()
    {
        var timeout = new TaskCanceledException("The request timed out.");
        var inner = new SequencedLanguageModel(timeout);

        var act = () => create(inner, RetryOptions.None).CompleteAsync(request, TestContext.Current.CancellationToken);

        var exception = (await act.Should().ThrowAsync<LanguageModelException>()).Which;

        exception.Message.Should().Be("The language model call did not finish in time.");
        exception.InnerException.Should().BeSameAs(timeout);
    }

    [Fact]
    public async Task CompleteAsync_Should_PassTheCancellationOfTheRunOn_WithoutTryingAgain()
    {
        using var source = new CancellationTokenSource();
        var inner = new SequencedLanguageModel(
            (Func<CancellationToken, Task<LanguageModelResponse>>)(async token =>
            {
                await source.CancelAsync();
                token.ThrowIfCancellationRequested();

                return response;
            }),
            response);

        var act = () => create(inner).CompleteAsync(request, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        inner.Calls.Should().Be(1);
        clock.Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task CompleteAsync_Should_StopWaiting_When_TheRunIsCancelledDuringTheWait()
    {
        using var source = new CancellationTokenSource();
        var waiting = new ManualTimeProvider();
        var inner = new SequencedLanguageModel(new LanguageModelException("GapGPT request failed with status 503.", 503), response);
        var model = new ResilientLanguageModel(inner, new RetryOptions(), new RunMonitor(logger, new ProductionOptions(timeProvider: waiting)));

        var pending = model.CompleteAsync(request, source.Token);

        pending.IsCompleted.Should().BeFalse();
        await source.CancelAsync();

        var act = () => pending;

        await act.Should().ThrowAsync<OperationCanceledException>();
        inner.Calls.Should().Be(1);
    }

    [Fact]
    public async Task CompleteAsync_Should_WaitUntilTheTimeHasPassed()
    {
        var waiting = new ManualTimeProvider();
        var inner = new SequencedLanguageModel(new LanguageModelException("GapGPT request failed with status 503.", 503), response);
        var model = new ResilientLanguageModel(inner, new RetryOptions(), new RunMonitor(logger, new ProductionOptions(timeProvider: waiting)));

        var pending = model.CompleteAsync(request, TestContext.Current.CancellationToken);

        waiting.Advance(TimeSpan.FromMilliseconds(999));
        pending.IsCompleted.Should().BeFalse();
        inner.Calls.Should().Be(1);

        waiting.Advance(TimeSpan.FromMilliseconds(1));

        (await pending).Should().BeSameAs(response);
        inner.Calls.Should().Be(2);
    }

    [Fact]
    public async Task StreamAsync_Should_PassTheStreamOn()
    {
        LanguageModelChunk[] chunks = [new("Hel"), new("lo", FinishReason.Stop)];
        var inner = new SequencedLanguageModel((object)chunks);
        List<LanguageModelChunk> actual = [];

        await foreach (var chunk in create(inner).StreamAsync(request, TestContext.Current.CancellationToken))
        {
            actual.Add(chunk);
        }

        actual.Should().Equal(chunks);
    }

    [Fact]
    public async Task CompleteAsync_Should_Throw_When_TheRequestIsMissing()
    {
        var act = () => create(new SequencedLanguageModel()).CompleteAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private ResilientLanguageModel create(SequencedLanguageModel inner, RetryOptions? options = null) =>
        new(inner, options ?? new RetryOptions(), new RunMonitor(logger, new ProductionOptions(timeProvider: clock)));
}
