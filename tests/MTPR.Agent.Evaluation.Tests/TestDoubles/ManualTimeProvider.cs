namespace MTPR.Agent.Evaluation.Tests.TestDoubles;

/// <summary>
/// A clock that shows the time that the test sets.
/// </summary>
internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    /// <summary>
    /// Gets or sets the time that the clock shows.
    /// </summary>
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
