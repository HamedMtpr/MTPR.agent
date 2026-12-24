using System.Globalization;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Counts what a runner uses, stops it when a limit is used up, and reports what it used.
/// The time runs from the first model call or tool call of the runner.
/// </summary>
internal sealed class RunBudget(ResourceLimitOptions limits, PricingOptions pricing, TimeProvider timeProvider)
{
    private readonly Lock gate = new();
    private readonly List<ModelCounter> models = [];
    private readonly List<ToolCounter> tools = [];
    private long? started;
    private int modelCalls;
    private int modelRetries;
    private int toolCalls;
    private int deniedCalls;
    private int commands;
    private long tokens;
    private decimal cost;
    private TimeSpan modelDuration;
    private TimeSpan toolDuration;
    private TimeSpan commandDuration;

    /// <summary>
    /// Gets what the runner counted so far.
    /// </summary>
    public RunCounts Counts
    {
        get
        {
            lock (gate)
            {
                return new(modelCalls, modelRetries, toolCalls, deniedCalls);
            }
        }
    }

    /// <exception cref="ResourceLimitException">The time, the model calls, the tokens or the cost of the runner are used up.</exception>
    public void EnsureModelCallAllowed()
    {
        lock (gate)
        {
            ensureTime();
            ensure("model calls", modelCalls, limits.MaxModelCalls, "model calls");
            ensure("tokens", tokens, limits.MaxTotalTokens, "tokens");
            ensure("cost", cost, limits.MaxCost, pricing.Currency);
        }
    }

    /// <exception cref="ResourceLimitException">The time or the tool calls of the runner are used up.</exception>
    public void EnsureToolCallAllowed()
    {
        lock (gate)
        {
            ensureTime();
            ensure("tool calls", toolCalls, limits.MaxToolCalls, "tool calls");
        }
    }

    /// <returns>The price of the call, or <see langword="null"/> when no price is known for the model.</returns>
    public decimal? RecordModelCall(string model, TokenUsage usage, bool estimated, TimeSpan duration)
    {
        lock (gate)
        {
            var price = pricing.Find(model)?.CostOf(usage.PromptTokens, usage.CompletionTokens);
            var counter = models.Find(candidate => candidate.Model == model);

            if (counter is null)
            {
                counter = new(model);
                models.Add(counter);
            }

            counter.Calls++;
            counter.PromptTokens += usage.PromptTokens;
            counter.CompletionTokens += usage.CompletionTokens;
            counter.Estimated |= estimated;

            // A model has a price for every call or for none, so its cost is known as long as its price is.
            counter.Cost = price is { } known ? counter.Cost.GetValueOrDefault() + known : null;

            modelCalls++;
            tokens += usage.TotalTokens;
            cost += price ?? 0;
            modelDuration += duration;

            return price;
        }
    }

    public void RecordModelFailure(TimeSpan duration)
    {
        lock (gate)
        {
            modelDuration += duration;
        }
    }

    public void RecordModelRetry()
    {
        lock (gate)
        {
            modelRetries++;
        }
    }

    public void RecordToolCall(string tool, ToolStatus status, TimeSpan duration)
    {
        lock (gate)
        {
            var counter = tools.Find(candidate => candidate.Tool == tool);

            if (counter is null)
            {
                counter = new(tool);
                tools.Add(counter);
            }

            counter.Calls++;
            counter.Failures += status == ToolStatus.Succeeded ? 0 : 1;
            counter.Duration += duration;
            counter.Longest = duration > counter.Longest ? duration : counter.Longest;

            toolCalls++;
            deniedCalls += status == ToolStatus.Denied ? 1 : 0;
            toolDuration += duration;
        }
    }

    public void RecordCommand(TimeSpan duration)
    {
        lock (gate)
        {
            commands++;
            commandDuration += duration;
        }
    }

    public RunReport CreateReport()
    {
        lock (gate)
        {
            return new(
                elapsed(),
                modelCalls,
                modelRetries,
                modelDuration,
                models.Sum(model => model.PromptTokens),
                models.Sum(model => model.CompletionTokens),
                models.TrueForAll(model => model.Cost is not null) ? cost : null,
                pricing.Currency,
                toolCalls,
                toolDuration,
                commands,
                commandDuration,
                [.. models.Select(model => new ModelUsage(model.Model, model.Calls, model.PromptTokens, model.CompletionTokens, model.Estimated, model.Cost))],
                [.. tools.Select(tool => new ToolUsage(tool.Tool, tool.Calls, tool.Failures, tool.Duration, tool.Longest))]);
        }
    }

    private TimeSpan elapsed() =>
        started is { } start ? timeProvider.GetElapsedTime(start) : TimeSpan.Zero;

    private void ensureTime()
    {
        started ??= timeProvider.GetTimestamp();

        if (limits.MaxDuration is { } max && elapsed() >= max)
        {
            throw new ResourceLimitException(
                "duration",
                string.Create(CultureInfo.InvariantCulture, $"The run reached its time limit of {max}: it has been working for {elapsed()}."));
        }
    }

    // An amount of money is written without the zeros that its calculation left at its end.
    private static void ensure<T>(string limit, T used, T? max, string unit)
        where T : struct, IComparable<T>, IFormattable
    {
        if (max is { } bound && used.CompareTo(bound) >= 0)
        {
            throw new ResourceLimitException(
                limit,
                string.Create(CultureInfo.InvariantCulture, $"The run reached its limit of {bound:0.##########} {unit}: it used {used:0.##########}."));
        }
    }

    private sealed class ModelCounter(string model)
    {
        public string Model => model;

        public int Calls { get; set; }

        public long PromptTokens { get; set; }

        public long CompletionTokens { get; set; }

        public bool Estimated { get; set; }

        public decimal? Cost { get; set; } = 0;
    }

    private sealed class ToolCounter(string tool)
    {
        public string Tool => tool;

        public int Calls { get; set; }

        public int Failures { get; set; }

        public TimeSpan Duration { get; set; }

        public TimeSpan Longest { get; set; }
    }
}
