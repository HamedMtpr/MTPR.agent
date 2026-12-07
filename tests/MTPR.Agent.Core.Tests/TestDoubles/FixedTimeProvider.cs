namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// A clock that shows the time a test gave it.
/// </summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
