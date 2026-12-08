namespace Mtpr.TestUtilities;

/// <summary>
/// The time limits of tests that run real tools.
/// </summary>
public static class TestTimeLimits
{
    /// <summary>
    /// Gets the longest time a test that runs the real .NET SDK may take.
    /// </summary>
    /// <remarks>
    /// The limit only stops a test that hangs. How long a build or a test run takes depends on the machine and on what else
    /// it is doing, so the limit is several times longer than the slowest of these tests on a slow machine.
    /// </remarks>
    public static readonly TimeSpan RealDotnet = TimeSpan.FromMinutes(15);
}
