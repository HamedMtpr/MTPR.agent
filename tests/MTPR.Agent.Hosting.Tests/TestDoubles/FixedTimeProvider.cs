namespace MTPR.Agent.Hosting.Tests.TestDoubles;

/// <summary>
/// A clock that stands still.
/// </summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
