using System.Text.Json.Serialization;

namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// One test run of a task, kept as evidence of what failed and what passed while the task was worked on.
/// </summary>
/// <param name="ChangesBefore">The number of changes that the task had made when the run started; 0 for a run before the first change.</param>
/// <param name="Target">The tested target; empty for the whole workspace.</param>
/// <param name="Filter">The test filter of the run; empty when every test of the target ran.</param>
/// <param name="Succeeded">Whether at least one test ran and none failed.</param>
/// <param name="TestCount">The number of executed tests.</param>
/// <param name="FailedTests">The displayed names of the failed tests. Several tests can have one name, so a name does not say which test failed.</param>
public sealed record TestRunRecord(
    int ChangesBefore,
    string Target,
    string Filter,
    bool Succeeded,
    int TestCount,
    IReadOnlyList<string> FailedTests)
{
    /// <summary>
    /// Gets the failed tests that the run told from every other test, so that a later run can show whether they pass. A failed test that is missing
    /// here is known by its name alone. All of them are missing in a checkpoint that was written before the tools recorded which test failed.
    /// </summary>
    public IReadOnlyList<TestIdentity> FailedIdentities { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the run happened before the first change of the task and executed every test of its target.
    /// </summary>
    [JsonIgnore]
    public bool IsBaseline => ChangesBefore == 0 && Filter.Length == 0;
}
