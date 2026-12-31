using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// The tests of one test run by their outcome.
/// </summary>
/// <param name="Passed">The displayed names of the tests that passed. Several tests can have one name.</param>
/// <param name="Failed">The displayed names of the tests that failed.</param>
/// <param name="PassedIdentities">The tests that passed, without those that the run does not tell from another test.</param>
/// <param name="FailedIdentities">The tests that failed, without those that the run does not tell from another test.</param>
internal sealed record TestOutcomes(
    IReadOnlyList<string> Passed,
    IReadOnlyList<string> Failed,
    IReadOnlyList<TestIdentity> PassedIdentities,
    IReadOnlyList<TestIdentity> FailedIdentities);
