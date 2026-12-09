using System.Globalization;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

public sealed class RunBudgetTests : UnitTest
{
    private static readonly PricingOptions pricing = new(new Dictionary<string, ModelPrice> { ["priced"] = new(1m, 2m) });

    private readonly FixedTimeProvider clock = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void CreateReport_Should_BeEmpty_BeforeTheRunnerDidAnything()
    {
        var report = budget().CreateReport();

        report.Duration.Should().Be(TimeSpan.Zero);
        report.ModelCalls.Should().Be(0);
        report.ToolCalls.Should().Be(0);
        report.Commands.Should().Be(0);
        report.Cost.Should().Be(0m);
        report.Currency.Should().Be("USD");
        report.Models.Should().BeEmpty();
        report.Tools.Should().BeEmpty();
    }

    [Fact]
    public void CreateReport_Should_AddUpWhatTheRunnerUsed()
    {
        var target = budget();

        target.EnsureModelCallAllowed();
        clock.Advance(TimeSpan.FromSeconds(3));
        target.RecordModelCall("priced", new TokenUsage(1_000_000, 500_000), estimated: false, TimeSpan.FromSeconds(3)).Should().Be(2m);
        target.RecordModelCall("priced", new TokenUsage(500_000, 0), estimated: true, TimeSpan.FromSeconds(1)).Should().Be(0.5m);
        target.RecordModelFailure(TimeSpan.FromSeconds(2));
        target.RecordModelRetry();
        target.RecordToolCall("read_file", succeeded: true, TimeSpan.FromSeconds(1));
        target.RecordToolCall("read_file", succeeded: false, TimeSpan.FromSeconds(4));
        target.RecordToolCall("read_file", succeeded: true, TimeSpan.FromSeconds(2));
        target.RecordToolCall("write_file", succeeded: true, TimeSpan.FromSeconds(1));
        target.RecordCommand(TimeSpan.FromSeconds(5));
        clock.Advance(TimeSpan.FromSeconds(17));

        var report = target.CreateReport();

        report.Duration.Should().Be(TimeSpan.FromSeconds(20));
        report.ModelCalls.Should().Be(2);
        report.ModelRetries.Should().Be(1);
        report.ModelDuration.Should().Be(TimeSpan.FromSeconds(6));
        report.PromptTokens.Should().Be(1_500_000);
        report.CompletionTokens.Should().Be(500_000);
        report.Cost.Should().Be(2.5m);
        report.ToolCalls.Should().Be(4);
        report.ToolDuration.Should().Be(TimeSpan.FromSeconds(8));
        report.Commands.Should().Be(1);
        report.CommandDuration.Should().Be(TimeSpan.FromSeconds(5));
        report.Models.Should().Equal(new ModelUsage("priced", 2, 1_500_000, 500_000, true, 2.5m));
        report.Tools.Should().Equal(
            new ToolUsage("read_file", 3, 1, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(4)),
            new ToolUsage("write_file", 1, 0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void CreateReport_Should_NotKnowTheCost_When_AModelHasNoPrice()
    {
        var target = budget();

        target.RecordModelCall("priced", new TokenUsage(1_000_000, 0), estimated: false, TimeSpan.Zero);
        target.RecordModelCall("unknown", new TokenUsage(10, 10), estimated: false, TimeSpan.Zero).Should().BeNull();
        target.RecordModelCall("unknown", new TokenUsage(10, 10), estimated: false, TimeSpan.Zero).Should().BeNull();

        var report = target.CreateReport();

        report.Cost.Should().BeNull();
        report.Models.Should().Equal(
            new ModelUsage("priced", 1, 1_000_000, 0, false, 1m),
            new ModelUsage("unknown", 2, 20, 20, false, null));
    }

    [Fact]
    public void EnsureModelCallAllowed_Should_Throw_When_TheModelCallsAreUsedUp()
    {
        var target = budget(new ResourceLimitOptions(maxModelCalls: 2));

        target.EnsureModelCallAllowed();
        target.RecordModelCall("priced", new TokenUsage(1, 1), estimated: false, TimeSpan.Zero);
        target.EnsureModelCallAllowed();
        target.RecordModelCall("priced", new TokenUsage(1, 1), estimated: false, TimeSpan.Zero);

        var act = target.EnsureModelCallAllowed;

        act.Should().Throw<ResourceLimitException>()
            .WithMessage("The run reached its limit of 2 model calls: it used 2.")
            .Which.Limit.Should().Be("model calls");
    }

    [Fact]
    public void EnsureModelCallAllowed_Should_Throw_When_TheTokensAreUsedUp()
    {
        var target = budget(new ResourceLimitOptions(maxTotalTokens: 1_000));

        target.RecordModelCall("priced", new TokenUsage(600, 300), estimated: false, TimeSpan.Zero);
        target.EnsureModelCallAllowed();
        target.RecordModelCall("priced", new TokenUsage(200, 50), estimated: false, TimeSpan.Zero);

        var act = target.EnsureModelCallAllowed;

        act.Should().Throw<ResourceLimitException>()
            .WithMessage("The run reached its limit of 1000 tokens: it used 1150.")
            .Which.Limit.Should().Be("tokens");
    }

    [Fact]
    public void EnsureModelCallAllowed_Should_WriteTheCostWithoutTheZerosOfItsCalculation()
    {
        var target = budget(new ResourceLimitOptions(maxCost: 0.0040m));

        // Two calls of 0.0025 add up to 0.0050, which is written as 0.005.
        target.RecordModelCall("priced", new TokenUsage(2_500, 0), estimated: false, TimeSpan.Zero);
        target.RecordModelCall("priced", new TokenUsage(2_500, 0), estimated: false, TimeSpan.Zero);

        var act = target.EnsureModelCallAllowed;

        target.CreateReport().Cost!.Value.ToString(CultureInfo.InvariantCulture).Should().Be("0.0050");
        act.Should().Throw<ResourceLimitException>().WithMessage("The run reached its limit of 0.004 USD: it used 0.005.");
    }

    [Fact]
    public void EnsureModelCallAllowed_Should_Throw_When_TheCostIsUsedUp()
    {
        var target = budget(new ResourceLimitOptions(maxCost: 1.5m));

        target.RecordModelCall("priced", new TokenUsage(1_000_000, 0), estimated: false, TimeSpan.Zero);
        target.EnsureModelCallAllowed();
        target.RecordModelCall("priced", new TokenUsage(0, 300_000), estimated: false, TimeSpan.Zero);

        var act = target.EnsureModelCallAllowed;

        act.Should().Throw<ResourceLimitException>()
            .WithMessage("The run reached its limit of 1.5 USD: it used 1.6.")
            .Which.Limit.Should().Be("cost");
    }

    [Fact]
    public void EnsureToolCallAllowed_Should_Throw_When_TheToolCallsAreUsedUp()
    {
        var target = budget(new ResourceLimitOptions(maxToolCalls: 1));

        target.EnsureToolCallAllowed();
        target.RecordToolCall("read_file", succeeded: false, TimeSpan.Zero);

        var act = target.EnsureToolCallAllowed;

        act.Should().Throw<ResourceLimitException>()
            .WithMessage("The run reached its limit of 1 tool calls: it used 1.")
            .Which.Limit.Should().Be("tool calls");
        ((Action)target.EnsureModelCallAllowed).Should().NotThrow();
    }

    [Fact]
    public void Ensure_Should_Throw_When_TheTimeIsUsedUp_CountedFromTheFirstCall()
    {
        var target = budget(new ResourceLimitOptions(maxDuration: TimeSpan.FromMinutes(10)));

        // The runner exists for a while before it starts to work, which does not count.
        clock.Advance(TimeSpan.FromHours(1));
        target.EnsureToolCallAllowed();
        clock.Advance(TimeSpan.FromMinutes(9));
        target.EnsureModelCallAllowed();
        clock.Advance(TimeSpan.FromMinutes(1));

        var model = target.EnsureModelCallAllowed;
        var tool = target.EnsureToolCallAllowed;

        model.Should().Throw<ResourceLimitException>()
            .WithMessage("The run reached its time limit of 00:10:00: it has been working for 00:10:00.")
            .Which.Limit.Should().Be("duration");
        tool.Should().Throw<ResourceLimitException>().Which.Limit.Should().Be("duration");
    }

    private RunBudget budget(ResourceLimitOptions? limits = null) =>
        new(limits ?? ResourceLimitOptions.None, pricing, clock);
}
