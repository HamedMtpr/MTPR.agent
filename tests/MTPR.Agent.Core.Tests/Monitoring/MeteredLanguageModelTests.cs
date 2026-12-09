using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

public sealed class MeteredLanguageModelTests : UnitTest
{
    private static readonly LanguageModelRequest request = new("priced", [new(ChatRole.System, new string('s', 40)), new(ChatRole.User, new string('u', 41))]);

    private readonly RecordingAuditLog audit = new();
    private readonly FixedTimeProvider clock = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task CompleteAsync_Should_RecordTheUsageThatTheProviderReports()
    {
        var response = new LanguageModelResponse("answer", FinishReason.Stop, new TokenUsage(1_000_000, 250_000));
        var monitor = create();
        var model = new MeteredLanguageModel(new SequencedLanguageModel(answerAfter(TimeSpan.FromSeconds(3), response)), monitor);

        var actual = await model.CompleteAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeSameAs(response);
        var report = monitor.Complete(new(AgentStatus.Succeeded, "Done."));

        report.Models.Should().Equal(new ModelUsage("priced", 1, 1_000_000, 250_000, false, 1.5m));
        report.ModelDuration.Should().Be(TimeSpan.FromSeconds(3));
        report.TokensAreEstimated.Should().BeFalse();
    }

    [Fact]
    public async Task CompleteAsync_Should_EstimateTheUsage_When_TheProviderReportsNone()
    {
        var monitor = create();
        var model = new MeteredLanguageModel(new SequencedLanguageModel(new LanguageModelResponse(new string('a', 9), FinishReason.Stop, null)), monitor);

        await model.CompleteAsync(request, TestContext.Current.CancellationToken);

        monitor.Complete(new(AgentStatus.Succeeded, "Done.")).Models.Should().Equal(new ModelUsage("priced", 1, 21, 3, true, 0.000027m));
    }

    [Fact]
    public async Task CompleteAsync_Should_RefuseTheCall_When_ALimitIsUsedUp()
    {
        var inner = new SequencedLanguageModel(new LanguageModelResponse("first", FinishReason.Stop, new TokenUsage(60, 50)));
        var model = new MeteredLanguageModel(inner, create(new ResourceLimitOptions(maxTotalTokens: 100)));

        await model.CompleteAsync(request, TestContext.Current.CancellationToken);
        var act = () => model.CompleteAsync(request, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ResourceLimitException>().WithMessage("The run reached its limit of 100 tokens: it used 110.");
        inner.Calls.Should().Be(1);
    }

    [Fact]
    public async Task CompleteAsync_Should_RecordAFailedCall_AndPassTheFailureOn()
    {
        var monitor = create();
        var failure = new LanguageModelException("GapGPT request failed with status 401.", 401);
        var model = new MeteredLanguageModel(new SequencedLanguageModel(failAfter(TimeSpan.FromSeconds(2), failure)), monitor);

        var act = () => model.CompleteAsync(request, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<LanguageModelException>()).Which.Should().BeSameAs(failure);
        audit.Only("model.failed").Data.ToJsonString().Should().Be("""{"model":"priced","error":"GapGPT request failed with status 401.","durationMs":2000}""");
        var report = monitor.Complete(new(AgentStatus.Failed, "Failed."));

        report.ModelCalls.Should().Be(0);
        report.ModelDuration.Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task CompleteAsync_Should_RecordNothing_When_TheRunIsCancelled()
    {
        using var source = new CancellationTokenSource();
        var inner = new SequencedLanguageModel((Func<CancellationToken, Task<LanguageModelResponse>>)(async token =>
        {
            await source.CancelAsync();
            token.ThrowIfCancellationRequested();

            return null!;
        }));
        var model = new MeteredLanguageModel(inner, create());

        var act = () => model.CompleteAsync(request, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        audit.Kinds.Should().NotContain("model.failed");
    }

    [Fact]
    public async Task StreamAsync_Should_PassTheChunksOn_AndEstimateTheUsage()
    {
        LanguageModelChunk[] chunks = [new("Hello"), new(", wor"), new("ld", FinishReason.Stop)];
        var monitor = create();
        var model = new MeteredLanguageModel(new SequencedLanguageModel((object)chunks), monitor);
        List<LanguageModelChunk> actual = [];

        await foreach (var chunk in model.StreamAsync(request, TestContext.Current.CancellationToken))
        {
            actual.Add(chunk);
        }

        actual.Should().Equal(chunks);
        monitor.Complete(new(AgentStatus.Succeeded, "Done.")).Models.Should().Equal(new ModelUsage("priced", 1, 21, 3, true, 0.000027m));
    }

    [Fact]
    public async Task StreamAsync_Should_RefuseTheCall_When_ALimitIsUsedUp()
    {
        var inner = new SequencedLanguageModel(new LanguageModelResponse("first", FinishReason.Stop, new TokenUsage(1, 1)));
        var model = new MeteredLanguageModel(inner, create(new ResourceLimitOptions(maxModelCalls: 1)));

        await model.CompleteAsync(request, TestContext.Current.CancellationToken);
        var act = async () =>
        {
            await foreach (var _ in model.StreamAsync(request, TestContext.Current.CancellationToken))
            {
            }
        };

        await act.Should().ThrowAsync<ResourceLimitException>();
        inner.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Members_Should_Throw_When_TheRequestIsMissing()
    {
        var model = new MeteredLanguageModel(new SequencedLanguageModel(), create());

        var complete = () => model.CompleteAsync(null!, TestContext.Current.CancellationToken);
        var stream = async () =>
        {
            await foreach (var _ in model.StreamAsync(null!, TestContext.Current.CancellationToken))
            {
            }
        };

        await complete.Should().ThrowAsync<ArgumentNullException>();
        await stream.Should().ThrowAsync<ArgumentNullException>();
    }

    private Func<CancellationToken, Task<LanguageModelResponse>> answerAfter(TimeSpan duration, LanguageModelResponse response) =>
        _ =>
        {
            clock.Advance(duration);

            return Task.FromResult(response);
        };

    private Func<CancellationToken, Task<LanguageModelResponse>> failAfter(TimeSpan duration, Exception exception) =>
        _ =>
        {
            clock.Advance(duration);

            return Task.FromException<LanguageModelResponse>(exception);
        };

    private RunMonitor create(ResourceLimitOptions? limits = null) =>
        new(
            new SpyAgentLogger(),
            new ProductionOptions(
                limits: limits,
                pricing: new(new Dictionary<string, ModelPrice> { ["priced"] = new(1m, 2m) }),
                auditLog: audit,
                timeProvider: clock));
}
