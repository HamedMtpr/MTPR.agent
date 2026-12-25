namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// What a test run came to.
/// </summary>
/// <param name="Executed">Number of tests that ran.</param>
/// <param name="Failed">Number of tests that ran and failed.</param>
/// <param name="Skipped">Number of tests that did not run.</param>
/// <param name="Failures">The failed tests. A long list is cut, so it can hold fewer tests than failed.</param>
public sealed record TestSummary(
    int Executed,
    int Failed,
    int Skipped,
    IReadOnlyList<TestFailure> Failures);
