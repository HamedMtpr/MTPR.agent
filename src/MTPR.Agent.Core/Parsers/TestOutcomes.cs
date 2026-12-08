namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// The names of the tests of one test run by their outcome.
/// </summary>
/// <param name="Passed">The names of the tests that passed.</param>
/// <param name="Failed">The names of the tests that failed.</param>
internal sealed record TestOutcomes(IReadOnlyList<string> Passed, IReadOnlyList<string> Failed);
