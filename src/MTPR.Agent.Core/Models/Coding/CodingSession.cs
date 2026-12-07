namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// State of one autonomous coding task: its plan and the latest verification results.
/// </summary>
public sealed class CodingSession
{
    private readonly List<string> changedPaths = [];

    /// <summary>
    /// Gets the current plan.
    /// </summary>
    public IReadOnlyList<PlanStep> Plan { get; private set; } = [];

    /// <summary>
    /// Gets the result of the latest build since the last change.
    /// </summary>
    public VerificationState Build { get; private set; }

    /// <summary>
    /// Gets the result of the latest test run since the last change.
    /// </summary>
    public VerificationState Tests { get; private set; }

    /// <summary>
    /// Gets the target of the latest build; empty means the whole workspace.
    /// </summary>
    public string BuildTarget { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the target of the latest test run; empty means the whole workspace.
    /// </summary>
    public string TestTarget { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the number of tests the latest run executed.
    /// </summary>
    public int TestCount { get; private set; }

    /// <summary>Gets coverage captured from the latest test execution.</summary>
    public CoverageEvidence? TestCoverage { get; private set; }

    /// <summary>Records the coverage evidence of the latest test execution.</summary>
    public void SetTestCoverage(CoverageEvidence? evidence) => TestCoverage = evidence;

    /// <summary>
    /// Gets the paths changed during the whole task; an empty entry means a change whose location is unknown.
    /// </summary>
    public IReadOnlyList<string> ChangedPaths => changedPaths;

    /// <summary>
    /// Gets the latest code review report; null when no review has been performed.
    /// </summary>
    public ReviewReport? Review { get; private set; }

    /// <summary>Gets the original task requirements for independent review.</summary>
    public string TaskRequirements { get; private set; } = string.Empty;

    /// <summary>Stores the task requirements without the author's conversation.</summary>
    public void SetTaskRequirements(string requirements)
    {
        ArgumentNullException.ThrowIfNull(requirements);
        TaskRequirements = requirements;
        Review = null;
    }

    /// <summary>
    /// Gets the Git commit captured before the first modifying tool, or an empty string when unavailable.
    /// </summary>
    public string? ReviewBaseCommit { get; private set; }

    /// <summary>
    /// Records the initial review baseline once.
    /// </summary>
    /// <param name="commit">Initial commit identifier, or empty if unavailable.</param>
    public void SetReviewBaseCommit(string commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        ReviewBaseCommit ??= commit;
    }

    /// <summary>
    /// Replaces the plan.
    /// </summary>
    /// <param name="steps">The new steps.</param>
    public void SetPlan(IReadOnlyList<PlanStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        Plan = steps;
    }

    /// <summary>
    /// Invalidates earlier build and test results because the code changed.
    /// </summary>
    /// <param name="path">The changed path relative to the workspace; empty when unknown.</param>
    public void RecordChange(string path = "")
    {
        changedPaths.Add(path);
        InvalidateVerification();
    }

    /// <summary>
    /// Invalidates verification without asserting that a file changed.
    /// </summary>
    public void InvalidateVerification()
    {
        Review = null;
        Build = VerificationState.NotRun;
        Tests = VerificationState.NotRun;
        BuildTarget = string.Empty;
        TestTarget = string.Empty;
        TestCount = 0;
        TestCoverage = null;
    }

    /// <summary>
    /// Records the outcome of a build.
    /// </summary>
    /// <param name="succeeded"><c>true</c> when the build succeeded.</param>
    /// <param name="target">The built target; empty for the whole workspace.</param>
    public void RecordBuild(bool succeeded, string target = "")
    {
        Build = toState(succeeded);
        BuildTarget = target;
    }

    /// <summary>
    /// Records the outcome of a test run.
    /// </summary>
    /// <param name="succeeded"><c>true</c> when all tests passed.</param>
    /// <param name="testCount">The number of tests that were executed.</param>
    /// <param name="target">The tested target; empty for the whole workspace.</param>
    public void RecordTests(bool succeeded, int testCount, string target = "")
    {
        Review = null;
        TestCoverage = null;
        Tests = toState(succeeded);
        TestCount = testCount;
        TestTarget = target;
    }

    /// <summary>
    /// Records the result of a code review.
    /// </summary>
    /// <param name="report">The review report.</param>
    public void SetReview(ReviewReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        Review = report;
    }

    private static VerificationState toState(bool succeeded) =>
        succeeded ? VerificationState.Passed : VerificationState.Failed;
}
