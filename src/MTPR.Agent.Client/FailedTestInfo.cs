namespace MTPR.Agent.Client;

/// <summary>
/// A test that failed.
/// </summary>
/// <param name="Name">The full name of the test.</param>
/// <param name="Message">The first lines of its failure.</param>
public sealed record FailedTestInfo(string Name, string Message);
