namespace MTPR.Agent.Hosting.Tests.TestDoubles;

/// <summary>
/// The clock of the system, which lets a test do something every time that somebody reads it.
/// </summary>
/// <param name="read">What the test does before the reader gets the time.</param>
public sealed class ObservedTimeProvider(Action read) : TimeProvider
{
    public override DateTimeOffset GetUtcNow()
    {
        read();

        return base.GetUtcNow();
    }
}
