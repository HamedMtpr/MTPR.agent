namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// A clock that shows the time a test gave it. What is measured with it took exactly as long as the test moved the time.
/// </summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => Now;

    public override long GetTimestamp() => Now.UtcTicks;

    public void Advance(TimeSpan duration) => Now += duration;
}
