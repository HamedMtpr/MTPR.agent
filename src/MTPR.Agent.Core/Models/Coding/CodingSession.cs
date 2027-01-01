using System.Collections.Immutable;
using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// State of one autonomous coding task: its plan, the latest verification results and the evidence that was collected on the way.
/// </summary>
public sealed class CodingSession
{
    private static readonly IReadOnlySet<string> noTests = new HashSet<string>();
    private static readonly IReadOnlySet<TestIdentity> noIdentities = new HashSet<TestIdentity>();

    private readonly List<string> changedPaths = [];
    private readonly List<ContentChange> contentChanges = [];
    private readonly List<TestRunRecord> testRuns = [];
    private readonly List<TestRunRecord> currentRuns = [];
    private readonly List<PackageUpgrade> packageUpgrades = [];
    private readonly List<RefusedCall> refusedCalls = [];
    private readonly List<DocumentationLookup> lookups = [];

    /// <summary>
    /// Gets the kind of engineering work that the task asks for.
    /// </summary>
    public EngineeringTaskKind TaskKind { get; private set; }

    /// <summary>
    /// Gets the current plan.
    /// </summary>
    public IReadOnlyList<PlanStep> Plan { get; private set; } = [];

    /// <summary>
    /// Gets what the agent recorded about the progress of the task: what was done, what was found out and what remains.
    /// </summary>
    public string ProgressNotes { get; private set; } = string.Empty;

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
    /// Gets every test run of the task in the order in which they happened.
    /// </summary>
    public IReadOnlyList<TestRunRecord> TestRuns => testRuns;

    /// <summary>
    /// Gets the runs of every test since the last change, in the order in which they happened. They describe the code as it is now.
    /// </summary>
    public IReadOnlyList<TestRunRecord> RunsSinceLastChange => currentRuns;

    /// <summary>
    /// Gets the displayed names of the tests that passed in the latest run of every test since the last change; empty when they are unknown.
    /// Several tests can have one name, so a name here does not say that a certain test passed.
    /// </summary>
    public IReadOnlySet<string> PassedTests { get; private set; } = noTests;

    /// <summary>
    /// Gets the tests that passed in the latest run of every test since the last change, as far as the run told them from every other test.
    /// </summary>
    public IReadOnlySet<TestIdentity> PassedIdentities { get; private set; } = noIdentities;

    /// <summary>
    /// Gets the paths changed during the whole task; an empty entry means a change whose location is unknown.
    /// </summary>
    public IReadOnlyList<string> ChangedPaths => changedPaths;

    /// <summary>
    /// Gets the packages whose version the task changed.
    /// </summary>
    public IReadOnlyList<PackageUpgrade> PackageUpgrades => packageUpgrades;

    /// <summary>
    /// Gets the tool calls that did not run because the permissions, a policy of the host or the user refused them.
    /// They are known for the run in which they were refused and are not kept in a checkpoint.
    /// </summary>
    public IReadOnlyList<RefusedCall> RefusedCalls => refusedCalls;

    /// <summary>
    /// Gets the searches in the documentation that the task made, each with what it returned, in the order of the first search.
    /// They are known for the run in which they were made and are not kept in a checkpoint.
    /// </summary>
    public IReadOnlyList<DocumentationLookup> Lookups => lookups;

    /// <summary>
    /// Gets the latest code review report; null when no review has been performed.
    /// </summary>
    public ReviewReport? Review { get; private set; }

    /// <summary>
    /// Gets the pull request that was prepared for the current changes; null when none was prepared since the last change.
    /// </summary>
    public PullRequestDraft? PullRequest { get; private set; }

    /// <summary>
    /// Gets how the earlier run of the task ended, when the session continues a task from its checkpoint;
    /// <see langword="null"/> for a task that starts now.
    /// </summary>
    public string? EarlierOutcome { get; private set; }

    /// <summary>
    /// Gets what identifies the content of the files that an earlier message of the same conversation changed and verified, by their paths
    /// relative to the workspace. A file that still has this content needs no verification again. It is empty for a task that is no message
    /// of a conversation.
    /// </summary>
    internal IReadOnlyDictionary<string, string> VerifiedEarlier { get; private set; } = ImmutableDictionary<string, string>.Empty;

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
    /// Sets the files that an earlier message of the same conversation verified.
    /// </summary>
    /// <param name="files">What identifies the content that was verified, by the path of the file relative to the workspace.</param>
    internal void SetVerifiedEarlier(IReadOnlyDictionary<string, string> files) => VerifiedEarlier = files;

    /// <summary>
    /// Sets the kind of engineering work that the task asks for.
    /// </summary>
    /// <param name="kind">The kind of the task.</param>
    public void SetTaskKind(EngineeringTaskKind kind) => TaskKind = kind;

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
    /// Replaces the progress notes.
    /// </summary>
    /// <param name="notes">What was done, what was found out and what remains.</param>
    public void SetProgressNotes(string notes)
    {
        ArgumentNullException.ThrowIfNull(notes);

        ProgressNotes = notes;
    }

    /// <summary>
    /// Invalidates earlier build and test results because the code changed.
    /// </summary>
    /// <param name="path">The changed path relative to the workspace; empty when unknown.</param>
    public void RecordChange(string path = "") => RecordChange(path, before: null, after: null);

    /// <summary>
    /// Invalidates earlier build and test results because the code changed, and keeps what the change did to the content of the file.
    /// </summary>
    /// <param name="path">The changed path relative to the workspace; empty when unknown.</param>
    /// <param name="before">What identifies the content of the file before the change; <see langword="null"/> when it is not known.</param>
    /// <param name="after">What identifies its content after the change; <see langword="null"/> when it is not known.</param>
    internal void RecordChange(string path, string? before, string? after)
    {
        changedPaths.Add(path);
        contentChanges.Add(new(testRuns.Count, path, before, after));
        InvalidateVerification();
    }

    /// <summary>
    /// Gets the files whose content is another one than before the first change of the task, as far as the task changed it; an empty entry means
    /// a change whose location is unknown. A file that got its old content back is none of them, although it stays one of <see cref="ChangedPaths"/>.
    /// </summary>
    internal IEnumerable<string> PathsWithNewContent => changedAfter(run: -1);

    /// <summary>
    /// Determines whether the code is another one than that of a test run, as far as the task changed it. Only the content of the files counts, and not
    /// the number of changes: a file that got its old content back is the file of that run. A content that is not known counts as another one.
    /// </summary>
    /// <param name="run">A test run of this session.</param>
    internal bool HasChangedSince(TestRunRecord run) => changedAfter(testRuns.LastIndexOf(run)).Any();

    /// <summary>
    /// Invalidates verification without asserting that a file changed.
    /// </summary>
    public void InvalidateVerification()
    {
        Review = null;
        PullRequest = null;
        Build = VerificationState.NotRun;
        Tests = VerificationState.NotRun;
        BuildTarget = string.Empty;
        TestTarget = string.Empty;
        TestCount = 0;
        TestCoverage = null;
        forgetPassedTests();
        currentRuns.Clear();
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
        PullRequest = null;
        TestCoverage = null;
        forgetPassedTests();
        Tests = toState(succeeded);
        TestCount = testCount;
        TestTarget = target;
    }

    /// <summary>
    /// Adds a test run to the evidence of the task. A run of every test also replaces the tests that pass now.
    /// A filtered run is kept as evidence only: it verifies nothing, and it takes nothing back but a pull request that does not know its failures.
    /// </summary>
    /// <param name="run">The run to keep.</param>
    /// <param name="passedTests">The displayed names of the tests that passed in the run; empty when they are unknown.</param>
    /// <param name="passedIdentities">The tests that passed and that the run told from every other test; <see langword="null"/> when none is known.</param>
    public void RecordTestRun(TestRunRecord run, IEnumerable<string> passedTests, IEnumerable<TestIdentity>? passedIdentities = null)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(passedTests);

        testRuns.Add(run);

        if (run.Filter.Length == 0)
        {
            currentRuns.Add(run);
            PassedTests = passedTests.ToHashSet(StringComparer.Ordinal);
            PassedIdentities = passedIdentities?.ToHashSet() ?? noIdentities;
        }
        else if (run.FailedTests.Count > 0)
        {
            PullRequest = null;
        }
    }

    /// <summary>
    /// Records that the task changed the version of a package.
    /// </summary>
    /// <param name="upgrade">The package with its versions before and after the change.</param>
    public void RecordPackageUpgrade(PackageUpgrade upgrade)
    {
        ArgumentNullException.ThrowIfNull(upgrade);

        packageUpgrades.Add(upgrade);
    }

    /// <summary>
    /// Records that a tool call was refused. A call that was refused before is kept once.
    /// </summary>
    /// <param name="call">The call with the reason of its refusal.</param>
    public void RecordRefusedCall(RefusedCall call)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (!refusedCalls.Contains(call))
        {
            refusedCalls.Add(call);
        }
    }

    /// <summary>
    /// Records a search in the documentation. A search that was made before keeps its place and gets the latest result.
    /// </summary>
    /// <param name="lookup">The search with what it returned.</param>
    public void RecordLookup(DocumentationLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        var earlier = lookups.FindIndex(candidate => candidate.Tool == lookup.Tool && candidate.Arguments == lookup.Arguments);

        if (earlier < 0)
        {
            lookups.Add(lookup);
        }
        else
        {
            lookups[earlier] = lookup;
        }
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

    /// <summary>
    /// Stores the pull request that was prepared for the current changes.
    /// </summary>
    /// <param name="draft">The title and the description.</param>
    public void SetPullRequest(PullRequestDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        PullRequest = draft;
    }

    /// <summary>
    /// Restores what an earlier run of the task left behind, so that the task can be continued.
    /// The build, test and review results are not restored: the workspace may have changed, so they must be established again.
    /// </summary>
    /// <param name="plan">The plan with the progress of its steps.</param>
    /// <param name="progressNotes">The progress notes.</param>
    /// <param name="changes">The paths that the task changed.</param>
    /// <param name="reviewBaseCommit">The Git commit of the task baseline; null when no change was made yet.</param>
    /// <param name="runs">The test runs of the task.</param>
    /// <param name="upgrades">The packages whose version the task changed.</param>
    /// <param name="earlierOutcome">How the earlier run ended, as a sentence for the instructions of the next run.</param>
    public void Restore(
        IReadOnlyList<PlanStep> plan,
        string progressNotes,
        IEnumerable<string> changes,
        string? reviewBaseCommit,
        IEnumerable<TestRunRecord> runs,
        IEnumerable<PackageUpgrade> upgrades,
        string earlierOutcome)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(upgrades);
        ArgumentException.ThrowIfNullOrWhiteSpace(earlierOutcome);

        SetPlan(plan);
        SetProgressNotes(progressNotes);
        changedPaths.AddRange(changes);
        ReviewBaseCommit = reviewBaseCommit;
        testRuns.AddRange(runs);
        packageUpgrades.AddRange(upgrades);
        EarlierOutcome = earlierOutcome;

        // Nobody watched the files between the two runs of the task, so what failed in the earlier one can pass now because of a change.
        contentChanges.Add(new(testRuns.Count, string.Empty, Before: null, After: null));
    }

    /// <param name="run">The position of a test run; -1 for the time before the first one.</param>
    private IEnumerable<string> changedAfter(int run) =>
        contentChanges
            .Where(change => change.RunsBefore > run)
            .GroupBy(change => change.Path, StringComparer.Ordinal)
            .Where(changes => changes.First().Before is not { } before || before != changes.Last().After)
            .Select(changes => changes.Key);

    private void forgetPassedTests()
    {
        PassedTests = noTests;
        PassedIdentities = noIdentities;
    }

    private static VerificationState toState(bool succeeded) =>
        succeeded ? VerificationState.Passed : VerificationState.Failed;

    /// <param name="RunsBefore">The number of test runs that had happened when the file changed.</param>
    /// <param name="Path">The path of the file; empty when nobody knows what changed.</param>
    /// <param name="Before">What identifies the content before the change; <see langword="null"/> when it is not known.</param>
    /// <param name="After">What identifies the content after the change; <see langword="null"/> when it is not known.</param>
    private readonly record struct ContentChange(int RunsBefore, string Path, string? Before, string? After);
}
