using System.Numerics;

namespace MTPR.Agent.Core.Options;

/// <summary>
/// What a runner may use. A limit that is not set does not restrict the runner.
/// The limits on time, calls, tokens and cost are checked before every model call and every tool call;
/// what is running at that moment is not interrupted.
/// </summary>
public sealed class ResourceLimitOptions
{
    /// <summary>
    /// Gets the options without any limit.
    /// </summary>
    public static ResourceLimitOptions None { get; } = new();

    /// <summary>
    /// Gets the longest time a runner may work, counted from its first model call or tool call.
    /// </summary>
    public TimeSpan? MaxDuration { get; }

    /// <summary>
    /// Gets the upper bound on the prompt and completion tokens of all model calls together.
    /// </summary>
    public long? MaxTotalTokens { get; }

    /// <summary>
    /// Gets the upper bound on the price of the tokens of all model calls together, in the currency of the prices.
    /// </summary>
    public decimal? MaxCost { get; }

    /// <summary>
    /// Gets the upper bound on the number of model calls.
    /// </summary>
    public int? MaxModelCalls { get; }

    /// <summary>
    /// Gets the upper bound on the number of tool calls, including the calls that were denied.
    /// </summary>
    public int? MaxToolCalls { get; }

    /// <summary>
    /// Gets the upper bound on the characters of one tool result. Of a longer result the beginning and the end are kept.
    /// </summary>
    public int? MaxToolOutputCharacters { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="maxDuration">The longest time a runner may work, counted from its first model call or tool call.</param>
    /// <param name="maxTotalTokens">Upper bound on the prompt and completion tokens of all model calls together.</param>
    /// <param name="maxCost">Upper bound on the price of the tokens of all model calls together.</param>
    /// <param name="maxModelCalls">Upper bound on the number of model calls.</param>
    /// <param name="maxToolCalls">Upper bound on the number of tool calls.</param>
    /// <param name="maxToolOutputCharacters">Upper bound on the characters of one tool result.</param>
    public ResourceLimitOptions(
        TimeSpan? maxDuration = null,
        long? maxTotalTokens = null,
        decimal? maxCost = null,
        int? maxModelCalls = null,
        int? maxToolCalls = null,
        int? maxToolOutputCharacters = null)
    {
        if (maxDuration is { } duration)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero, nameof(maxDuration));
        }

        MaxDuration = maxDuration;
        MaxTotalTokens = positive(maxTotalTokens, nameof(maxTotalTokens));
        MaxCost = positive(maxCost, nameof(maxCost));
        MaxModelCalls = positive(maxModelCalls, nameof(maxModelCalls));
        MaxToolCalls = positive(maxToolCalls, nameof(maxToolCalls));
        MaxToolOutputCharacters = positive(maxToolOutputCharacters, nameof(maxToolOutputCharacters));
    }

    /// <summary>
    /// Says why no run can keep the limit on the cost: nobody gave the price of its model, so what the run costs is not known.
    /// </summary>
    /// <param name="pricing">The prices of the models.</param>
    /// <param name="model">The identifier of the model of the run.</param>
    /// <returns>The reason, or <see langword="null"/> when the cost is not limited or the price is known.</returns>
    internal string? CostProblem(PricingOptions pricing, string model) =>
        MaxCost is not null && pricing.Find(model) is null
            ? $"A cost limit needs the price of the model '{model}', because a cost that is not known cannot be limited."
            : null;

    private static T? positive<T>(T? value, string name)
        where T : struct, INumberBase<T>
    {
        if (value is { } number)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number, name);
        }

        return value;
    }
}
