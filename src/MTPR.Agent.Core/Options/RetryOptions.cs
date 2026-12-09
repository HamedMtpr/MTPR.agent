namespace MTPR.Agent.Core.Options;

/// <summary>
/// How often and how patiently a model call that failed for a passing reason is tried again.
/// </summary>
public sealed class RetryOptions
{
    /// <summary>
    /// Default number of attempts of one model call, including the first one.
    /// </summary>
    public const int DefaultMaxAttempts = 4;

    /// <summary>
    /// Gets the default wait before the second attempt.
    /// </summary>
    public static readonly TimeSpan DefaultInitialDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets the default longest wait between two attempts.
    /// </summary>
    public static readonly TimeSpan DefaultMaxDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the options that try a model call once.
    /// </summary>
    public static RetryOptions None { get; } = new(maxAttempts: 1);

    /// <summary>
    /// Gets the number of attempts of one model call, including the first one.
    /// </summary>
    public int MaxAttempts { get; }

    /// <summary>
    /// Gets the wait before the second attempt. It doubles with every further attempt.
    /// </summary>
    public TimeSpan InitialDelay { get; }

    /// <summary>
    /// Gets the longest wait between two attempts. A provider that asks for a longer wait is not asked again.
    /// </summary>
    public TimeSpan MaxDelay { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="maxAttempts">The number of attempts of one model call, including the first one.</param>
    /// <param name="initialDelay">The wait before the second attempt; it doubles with every further attempt.</param>
    /// <param name="maxDelay">The longest wait between two attempts.</param>
    public RetryOptions(int maxAttempts = DefaultMaxAttempts, TimeSpan? initialDelay = null, TimeSpan? maxDelay = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);

        var first = initialDelay ?? DefaultInitialDelay;
        var longest = maxDelay ?? DefaultMaxDelay;

        ArgumentOutOfRangeException.ThrowIfLessThan(first, TimeSpan.Zero, nameof(initialDelay));
        ArgumentOutOfRangeException.ThrowIfLessThan(longest, first, nameof(maxDelay));

        MaxAttempts = maxAttempts;
        InitialDelay = first;
        MaxDelay = longest;
    }

    /// <summary>
    /// Calculates the wait after a failed attempt.
    /// </summary>
    /// <param name="attempt">The number of the attempt that failed, starting with 1.</param>
    /// <returns>The initial wait doubled for every earlier failure, and at most the longest wait.</returns>
    public TimeSpan DelayAfter(int attempt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);

        // Beyond this many doublings every wait is the longest one, and the factor would not fit into a number any more.
        var doublings = Math.Min(attempt - 1, 30);
        var delay = InitialDelay.TotalMilliseconds * (1L << doublings);

        return delay >= MaxDelay.TotalMilliseconds ? MaxDelay : TimeSpan.FromMilliseconds(delay);
    }
}
