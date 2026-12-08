using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Models.Engineering;

/// <summary>
/// The saved state of an engineering task: what was asked, how far the work got and the evidence that was collected.
/// It is enough to continue the task in a new run without the conversation of the earlier one.
/// </summary>
/// <param name="Id">The identifier of the task.</param>
/// <param name="Description">The natural-language description of the task.</param>
/// <param name="Kind">The kind of engineering work.</param>
/// <param name="Target">The solution or project that is built and tested for the task; empty for the whole workspace.</param>
/// <param name="Status">How the latest run ended; <see langword="null"/> while a run is in progress or when it was interrupted.</param>
/// <param name="Summary">The summary of the latest run; empty while a run is in progress.</param>
/// <param name="Runs">The number of runs that worked on the task.</param>
/// <param name="Iterations">The number of loop iterations that all runs together used.</param>
/// <param name="CreatedAt">When the task started.</param>
/// <param name="UpdatedAt">When the state was saved.</param>
/// <param name="Plan">The plan with the progress of its steps.</param>
/// <param name="ProgressNotes">What the agent recorded about the progress of the task.</param>
/// <param name="ChangedPaths">The paths that the task changed; an empty entry means a change whose location is unknown.</param>
/// <param name="ReviewBaseCommit">The Git commit from before the first change; empty when unavailable and <see langword="null"/> before the first change.</param>
/// <param name="TestRuns">The test runs of the task in the order in which they happened.</param>
/// <param name="PackageUpgrades">The packages whose version the task changed.</param>
/// <param name="PullRequest">The pull request that was prepared for the saved state of the changes, when there is one.</param>
public sealed record TaskCheckpoint(
    string Id,
    string Description,
    EngineeringTaskKind Kind,
    string Target,
    AgentStatus? Status,
    string Summary,
    int Runs,
    int Iterations,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PlanStep> Plan,
    string ProgressNotes,
    IReadOnlyList<string> ChangedPaths,
    string? ReviewBaseCommit,
    IReadOnlyList<TestRunRecord> TestRuns,
    IReadOnlyList<PackageUpgrade> PackageUpgrades,
    PullRequestDraft? PullRequest);
