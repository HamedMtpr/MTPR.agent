using MTPR.Agent.Core.Abstractions.Auditing;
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
    public async Task Members_Should_NotAskTheModel_When_AnEntryIsMissingInTheAuditLog()
    {
        var inner = new SequencedLanguageModel(new LanguageModelResponse("first", FinishReason.Stop, new TokenUsage(60, 50)));
        var model = new MeteredLanguageModel(inner, create(auditLog: ThrowingAuditLog.AtTheFirst("model.called")));
        var complete = () => model.CompleteAsync(request, TestContext.Current.CancellationToken);
        var stream = async () =>
        {
            await foreach (var _ in model.StreamAsync(request, TestContext.Current.CancellationToken))
            {
            }
        };

        // The model answered the first call, and nobody could say later what that call used. No call follows it.
        await complete.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        await complete.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        await stream.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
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
    public async Task CompleteAsync_Should_RecordThePurpose_AndTheTokensOfTheCacheAndOfTheReasoning()
    {
        var model = new MeteredLanguageModel(
            new SequencedLanguageModel(
                new LanguageModelResponse("review", FinishReason.Stop, new TokenUsage(100, 20) { CachedPromptTokens = 64, ReasoningTokens = 5 }),
                new LanguageModelResponse("answer", FinishReason.Stop, new TokenUsage(100, 20))),
            create());

        await model.CompleteAsync(request with { Purpose = ModelCallPurposes.Review }, TestContext.Current.CancellationToken);
        await model.CompleteAsync(request, TestContext.Current.CancellationToken);

        var calls = audit.Entries.Where(entry => entry.Kind == "model.called").Select(entry => entry.Data).ToList();

        calls[0]["purpose"]!.GetValue<string>().Should().Be("review");
        calls[0]["cachedPromptTokens"]!.GetValue<int>().Should().Be(64);
        calls[0]["reasoningTokens"]!.GetValue<int>().Should().Be(5);

        // What nobody said, and what a provider did not report, is left out and not written as zero.
        calls[1].ContainsKey("purpose").Should().BeFalse();
        calls[1].ContainsKey("cachedPromptTokens").Should().BeFalse();
        calls[1].ContainsKey("reasoningTokens").Should().BeFalse();
    }

    [Fact]
    public async Task CompleteAsync_Should_EstimateTheToolsAndTheCalls_When_TheProviderReportsNone()
    {
        var monitor = create();
        var withTools = request with
        {
            Messages = [.. request.Messages, new(ChatRole.Assistant, string.Empty) { ToolCalls = [new("id", "read_file", "{}")] }],
            Tools = [new ToolDefinition("t", "d", JsonTestData.Parse("{}"))],
        };
        var response = new LanguageModelResponse("abc", FinishReason.ToolCalls, null) { ToolCalls = [new("x", "list", """{"a":1}""")] };
        var model = new MeteredLanguageModel(new SequencedLanguageModel(response), monitor);

        await model.CompleteAsync(withTools, TestContext.Current.CancellationToken);

        // The request carries 81 characters of text, 4 of the definition of a tool and 11 of a call; the answer 3 of text and 11 of a call.
        monitor.Complete(new(AgentStatus.Succeeded, "Done.")).Models.Should().Equal(new ModelUsage("priced", 1, 24, 4, true, 0.000032m));
    }

    [Fact]
    public async Task StreamAsync_Should_EstimateThePartsOfTheCalls()
    {
        LanguageModelChunk[] chunks =
        [
            new("ab") { ToolCalls = [new(0, "id", "read", "{}")] },
            new(string.Empty, FinishReason.ToolCalls) { ToolCalls = [new(0, null, null, "xy")] },
        ];
        var monitor = create();
        var model = new MeteredLanguageModel(new SequencedLanguageModel((object)chunks), monitor);

        await foreach (var _ in model.StreamAsync(request, TestContext.Current.CancellationToken))
        {
        }

        monitor.Complete(new(AgentStatus.Succeeded, "Done.")).Models.Should().Equal(new ModelUsage("priced", 1, 21, 3, true, 0.000027m));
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

    private RunMonitor create(ResourceLimitOptions? limits = null, IAuditLog? auditLog = null) =>
        new(
            new SpyAgentLogger(),
            new ProductionOptions(
                limits: limits,
                pricing: new(new Dictionary<string, ModelPrice> { ["priced"] = new(1m, 2m) }),
                auditLog: auditLog ?? audit,
                timeProvider: clock));
}
