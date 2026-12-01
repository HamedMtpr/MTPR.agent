namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// A failed test found in test output.
/// </summary>
/// <param name="Name">The fully qualified test name.</param>
/// <param name="Message">The first lines of the failure message.</param>
public sealed record TestFailure(string Name, string Message);
