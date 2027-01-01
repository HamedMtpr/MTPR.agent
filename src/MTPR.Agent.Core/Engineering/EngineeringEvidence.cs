using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Decides which evidence the kind of a task needs before the task may be completed, and what of it is still missing.
/// The evidence comes from what the tools recorded in the session, never from what the language model says.
/// </summary>
internal static class EngineeringEvidence
{
    private const int maxNamedItems = 5;

    /// <summary>
    /// Determines whether tasks of the kind start from tests that pass before the first change.
    /// </summary>
    public static bool NeedsBaseline(EngineeringTaskKind kind) =>
        kind is EngineeringTaskKind.Refactoring
            or EngineeringTaskKind.Migration
            or EngineeringTaskKind.DependencyUpgrade
            or EngineeringTaskKind.TestGeneration;

    /// <summary>
    /// Returns the run of every test from before the first change of the task, or <see langword="null"/> when there is none.
    /// </summary>
    public static TestRunRecord? BaselineOf(CodingSession session) => session.TestRuns.FirstOrDefault(run => run.IsBaseline);

    /// <summary>
    /// Returns the tests that failed during the task and pass in the latest run of every test: the proof that a bug was reproduced and fixed.
    /// Another test of the same name proves nothing, and neither does a test that one of the runs did not tell from the others.
    /// </summary>
    public static IReadOnlyList<TestIdentity> FixedTests(CodingSession session) =>
        [.. session.TestRuns.SelectMany(run => run.FailedIdentities).Distinct().Where(session.PassedIdentities.Contains)];

    /// <param name="session">Holds what the tools recorded during the task.</param>
    /// <param name="workspaceRoot">
    /// The workspace whose file system decides whether two targets are one project. Without it, two targets whose letters differ in case are two.
    /// </param>
    /// <returns>What the kind of the task still needs before completion, as instructions for the language model.</returns>
    public static IReadOnlyList<string> FindMissing(CodingSession session, string? workspaceRoot = null)
    {
        List<string> missing = [];
        var kind = session.TaskKind;

        if (kind is EngineeringTaskKind.Feature or EngineeringTaskKind.Migration)
        {
            addPlan(missing, session);
        }

        if (NeedsBaseline(kind))
        {
            addBaseline(missing, session, new(workspaceRoot), mustGrow: kind == EngineeringTaskKind.TestGeneration);
        }

        if (kind is EngineeringTaskKind.BugFix or EngineeringTaskKind.RegressionFix)
        {
            addReproduction(missing, session);
        }

        if (kind == EngineeringTaskKind.DependencyUpgrade && session.PackageUpgrades.Count == 0)
        {
            missing.Add("No package version was changed. Change it with update_package, so that the upgrade is recorded.");
        }

        return missing;
    }

    private static void addPlan(List<string> missing, CodingSession session)
    {
        var unfinished = session.Plan.Where(step => step.Status != PlanStepStatus.Done).Select(step => $"'{step.Description}'").ToList();

        if (session.Plan.Count == 0)
        {
            missing.Add("The task has no plan. Record its steps with update_plan and finish them.");
        }
        else if (unfinished.Count > 0)
        {
            missing.Add(
                $"The plan has {unfinished.Count} unfinished step(s): {name(unfinished)}. Finish them, or remove a step that is no longer needed with update_plan.");
        }
    }

    private static void addBaseline(List<string> missing, CodingSession session, PathIdentity places, bool mustGrow)
    {
        var baseline = BaselineOf(session);

        if (baseline is null)
        {
            missing.Add(
                "No run of every test from before the first change is known, so the task cannot show what worked before. It cannot be completed.");
        }
        else if (!baseline.Succeeded)
        {
            missing.Add(
                $"The tests failed before the first change ({baseline.FailedTests.Count} failed test(s) are known), so the task cannot show that it kept what worked. It cannot be completed.");
        }
        else
        {
            addComparison(missing, session, places, baseline, mustGrow);
        }
    }

    // Only a run of the same tests can be compared with the baseline, and only a run since the last change describes the code as it is now.
    // A checkpoint that was written before the tools recorded one form of a target holds it as the model wrote it.
    private static void addComparison(List<string> missing, CodingSession session, PathIdentity places, TestRunRecord baseline, bool mustGrow)
    {
        var latest = session.RunsSinceLastChange.LastOrDefault(run => places.AreOne(run.Target, baseline.Target));
        var tests = baseline.Target.Length == 0 ? "the tests of the whole workspace" : $"the tests of '{baseline.Target}'";

        if (latest is null)
        {
            missing.Add(
                $"The baseline of the task ran {tests}, and they did not run since the last change. Run them with run_tests, so that the task can show what it kept working.");
        }
        else if (!latest.Succeeded)
        {
            missing.Add($"The baseline of the task ran {tests}. They passed before the first change and fail now: fix what the task broke.");
        }
        else if (mustGrow && latest.TestCount <= baseline.TestCount)
        {
            missing.Add(
                $"The last run of {tests} executed {latest.TestCount} test(s) and {baseline.TestCount} ran before the first change. The task must add tests.");
        }
        else if (latest.TestCount < baseline.TestCount)
        {
            missing.Add(
                $"The last run of {tests} executed {latest.TestCount} test(s), but {baseline.TestCount} ran before the first change. No test may be lost: restore the missing tests.");
        }
    }

    private static void addReproduction(List<string> missing, CodingSession session)
    {
        var failed = session.TestRuns.SelectMany(run => run.FailedTests).Distinct(StringComparer.Ordinal).ToList();

        if (failed.Count == 0)
        {
            missing.Add(
                "The bug was not reproduced: no test failed during the task. Write or find a test that fails because of the bug and run it before the fix.");
        }
        else if (session.Tests == VerificationState.Passed && FixedTests(session).Count == 0)
        {
            missing.Add(explainMissingFix(session, failed));
        }

        if (string.IsNullOrWhiteSpace(session.ProgressNotes))
        {
            missing.Add("The cause of the bug was not recorded. Describe it with record_progress.");
        }
    }

    // Says why none of the tests that failed counts as fixed, although every test of the last run passed.
    private static string explainMissingFix(CodingSession session, List<string> failed)
    {
        if (session.PassedTests.Count == 0)
        {
            return "The last test run did not report the names of its tests, so it cannot be shown that a failing test passes now.";
        }

        var namedAgain = failed.Where(session.PassedTests.Contains).ToList();

        return namedAgain.Count == 0
            ? $"None of the tests that failed during the task passes in the last test run: {name(failed)}. The fix must make the reproducing test pass, and the test must stay."
            : $"No test that failed during the task can be identified in the last test run. A test of the same name passes, but nothing shows that it is the one that failed: {name(namedAgain)}. Put a test case back that was changed or removed. If none was, reproduce the bug again: run the test without the fix, so that it fails, and then run every test with the fix, both times with the same target. A test method without arguments can always be told from the others.";
    }

    private static string name(List<string> items) =>
        items.Count <= maxNamedItems
            ? string.Join(", ", items)
            : $"{string.Join(", ", items.Take(maxNamedItems))} and {items.Count - maxNamedItems} more";
}
