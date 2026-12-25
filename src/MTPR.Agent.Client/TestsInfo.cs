namespace MTPR.Agent.Client;

/// <summary>
/// What the tests of a tool call came to.
/// </summary>
/// <param name="Executed">The number of tests that ran.</param>
/// <param name="Failed">The number of tests that ran and failed.</param>
/// <param name="Skipped">The number of tests that did not run.</param>
/// <param name="Failures">The failed tests. A long list is cut, so it can hold fewer tests than failed.</param>
public sealed record TestsInfo(int Executed, int Failed, int Skipped, IReadOnlyList<FailedTestInfo> Failures);
