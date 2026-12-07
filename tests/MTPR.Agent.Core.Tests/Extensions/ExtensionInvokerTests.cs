using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionInvokerTests : UnitTest
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

    private readonly ManualTimeProvider time = new();

    [Fact]
    public async Task InvokeAsync_Should_ReturnResultOfAction()
    {
        var actual = await ExtensionInvoker.InvokeAsync(_ => Task.FromResult(42), timeout, time, TestContext.Current.CancellationToken);

        actual.Should().Be(42);
    }

    [Fact]
    public async Task InvokeAsync_Should_RunActionWithoutResult()
    {
        var ran = false;

        await ExtensionInvoker.InvokeAsync(
            _ =>
            {
                ran = true;

                return Task.CompletedTask;
            },
            timeout,
            time,
            TestContext.Current.CancellationToken);

        ran.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_Should_PassFailureOfActionOn()
    {
        var act = () => ExtensionInvoker.InvokeAsync<int>(
            _ => throw new InvalidOperationException("boom"),
            timeout,
            time,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
    }

    [Fact]
    public async Task InvokeAsync_Should_TimeOut_When_ActionHonoursCancellation()
    {
        var started = new TaskCompletionSource<CancellationToken>();
        var invocation = ExtensionInvoker.InvokeAsync(
            async token =>
            {
                started.SetResult(token);
                await Task.Delay(Timeout.Infinite, token);

                return 1;
            },
            timeout,
            time,
            TestContext.Current.CancellationToken);
        var observed = await started.Task;

        time.Advance(timeout);

        var act = () => invocation;

        await act.Should().ThrowAsync<ExtensionTimeoutException>().WithMessage("The extension did not respond within 30 seconds.");

        // The action was told to stop through the token it received.
        observed.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_Should_KeepWaiting_Until_TimeLimitPasses()
    {
        var started = new TaskCompletionSource();
        var never = new TaskCompletionSource<int>();
        var invocation = ExtensionInvoker.InvokeAsync(
            _ =>
            {
                started.SetResult();

                return never.Task;
            },
            timeout,
            time,
            TestContext.Current.CancellationToken);
        await started.Task;

        time.Advance(timeout - TimeSpan.FromMilliseconds(1));
        invocation.IsCompleted.Should().BeFalse();

        time.Advance(TimeSpan.FromMilliseconds(1));

        var act = () => invocation;

        // The caller is released although the action ignores the token.
        await act.Should().ThrowAsync<ExtensionTimeoutException>();
    }

    [Fact]
    public async Task InvokeAsync_Should_TimeOut_When_ActionBlocksItsThread()
    {
        using var release = new ManualResetEventSlim();
        var started = new TaskCompletionSource();
        var finished = new TaskCompletionSource();
        var invocation = ExtensionInvoker.InvokeAsync(
            _ =>
            {
                started.SetResult();
                release.Wait(CancellationToken.None);
                finished.SetResult();

                return Task.FromResult(1);
            },
            timeout,
            time,
            TestContext.Current.CancellationToken);
        await started.Task;

        time.Advance(timeout);

        var act = () => invocation;

        // The caller is released although the action still blocks its thread.
        await act.Should().ThrowAsync<ExtensionTimeoutException>();
        release.Set();
        await finished.Task;
    }

    [Fact]
    public async Task InvokeAsync_Should_TimeOut_When_SystemClockMeasuresTimeLimit()
    {
        var never = new TaskCompletionSource<int>();

        var act = () => ExtensionInvoker.InvokeAsync(
            _ => never.Task,
            TimeSpan.FromMilliseconds(50),
            TimeProvider.System,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ExtensionTimeoutException>().WithMessage("The extension did not respond within 0.05 seconds.");
    }

    [Fact]
    public async Task InvokeAsync_Should_Cancel_When_CallerCancelsDuringAction()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource<CancellationToken>();
        var never = new TaskCompletionSource<int>();
        var invocation = ExtensionInvoker.InvokeAsync(
            token =>
            {
                started.SetResult(token);

                return never.Task;
            },
            timeout,
            time,
            source.Token);
        var observed = await started.Task;

        await source.CancelAsync();

        var act = () => invocation;

        // The caller is released although the action ignores the token, and the action was told to stop.
        await act.Should().ThrowAsync<OperationCanceledException>();
        observed.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_Should_NotStartAction_When_CallerAlreadyCancelled()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var started = false;

        var act = () => ExtensionInvoker.InvokeAsync(
            _ =>
            {
                started = true;

                return Task.FromResult(1);
            },
            timeout,
            time,
            source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        started.Should().BeFalse();
    }

    [Fact]
    public async Task InvokeAsync_Should_PassCancellationOfActionOn_When_NeitherTimeLimitNorCallerCausedIt()
    {
        var act = () => ExtensionInvoker.InvokeAsync(
            _ => Task.FromException<int>(new OperationCanceledException("cancelled by the extension")),
            timeout,
            time,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>().WithMessage("cancelled by the extension");
    }

    [Fact]
    public async Task InvokeAsync_Should_Fail_When_ActionReturnsNoTask()
    {
        var withResult = () => ExtensionInvoker.InvokeAsync<int>(_ => null!, timeout, time, TestContext.Current.CancellationToken);
        var withoutResult = () => ExtensionInvoker.InvokeAsync(_ => (Task)null!, timeout, time, TestContext.Current.CancellationToken);

        await withResult.Should().ThrowAsync<InvalidOperationException>().WithMessage("The extension returned no task.");
        await withoutResult.Should().ThrowAsync<InvalidOperationException>().WithMessage("The extension returned no task.");
    }
}
