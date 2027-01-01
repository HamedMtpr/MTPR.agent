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
    /// Returns the tests that failed during the task and pass now because of a change, in the latest run of every test.
    /// Another test of the same name proves nothing, and neither does a test that one of the runs did not tell from the others.
    /// A success from before the last failure proves nothing either, although a filtered run that fails does not replace the run of every test.
    /// </summary>
    public static IReadOnlyList<TestIdentity> FixedTests(CodingSession session) =>
        [.. testsThatPassAgain(session).Where(test => passesBecauseOfAChange(test, session))];

    /// <summary>
    /// Returns the tests that failed during the task and pass now with the same code. No fix made them pass: their result depends on something else.
    /// </summary>
    public static IReadOnlyList<TestIdentity> UnstableTests(CodingSession session) =>
        [.. testsThatPassAgain(session).Where(test => !passesBecauseOfAChange(test, session))];

    /// <summary>
    /// Returns the package versions that the task changed. The tool records each version that it changes, and an upgrade that was taken back later is
    /// one of them. Only the files say what is left, so the list is empty when those that define the versions have their old content again.
    /// </summary>
    public static IReadOnlyList<PackageUpgrade> Upgrades(CodingSession session) =>
        session.ChangedPaths.Any(PackageCatalog.IsPackageFile)
        && !session.PathsWithNewContent.Any(path => path.Length == 0 || PackageCatalog.IsPackageFile(path))
            ? []
            : session.PackageUpgrades;

    /// <summary>
    /// Returns the names of the tests that failed in a filtered run after the latest run of every test had passed. That success is older than what is
    /// known about them now. The list is empty when that run failed, and when the code has changed since: then there is no success to doubt.
    /// </summary>
    public static IReadOnlyList<string> LaterFailures(CodingSession session) =>
        session.Tests == VerificationState.Passed
            ? [.. runsAfterTheLatestCompleteRun(session).SelectMany(run => run.FailedTests).Distinct(StringComparer.Ordinal)]
            : [];

    /// <summary>
    /// Returns what failed with the code as it is now although the latest run of every test passed. That run replaces the result of the one before it,
    /// also when it tested another project, and it says nothing about a test that it did not run. What passes in it is left out, and so is what
    /// <see cref="LaterFailures"/> names and a run that was repeated. Both lists are empty when that run failed, and when the code has changed since.
    /// </summary>
    /// <returns>
    /// The names of the tests, and the targets whose tests failed in a run that named none of them; an empty target stands for the whole workspace.
    /// </returns>
    public static (IReadOnlyList<string> Tests, IReadOnlyList<string> Targets) OtherFailures(CodingSession session)
    {
        if (session.Tests != VerificationState.Passed)
        {
            return ([], []);
        }

        var runs = session.TestRuns.Where(run => !session.HasChangedSince(run)).ToList();
        var failed = runs.Where((run, index) => !run.Succeeded && !runs.Skip(index + 1).Any(later => repeats(later, run))).ToList();

        var tests = failed
            .SelectMany(run => run.FailedTests.Where(test => !passesNow(test, run, session)))
            .Except(LaterFailures(session), StringComparer.Ordinal);
        var targets = failed
            .Where(run => run.Filter.Length == 0 && run.TestCount > 0 && run.FailedTests.Count == 0)
            .Select(run => run.Target)
            .Distinct(StringComparer.Ordinal);

        return ([.. tests], [.. targets]);
    }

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

        if (kind == EngineeringTaskKind.DependencyUpgrade)
        {
            addUpgrade(missing, session);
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

    private static void addUpgrade(List<string> missing, CodingSession session)
    {
        if (session.PackageUpgrades.Count == 0)
        {
            missing.Add(
                "No package version was changed with update_package, so no upgrade is recorded. Change the version with this tool. A version that it cannot change has to be written in plain text first, and a version that another tool changed has to get its old value back first.");
        }
        else if (Upgrades(session).Count == 0)
        {
            missing.Add(
                "The files that define the package versions have their old content again, so no package is upgraded. Change the version with update_package and keep the change.");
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
        else if (session.Tests == VerificationState.Passed && explainMissingFix(session, failed) is { } reason)
        {
            missing.Add(reason);
        }

        if (string.IsNullOrWhiteSpace(session.ProgressNotes))
        {
            missing.Add("The cause of the bug was not recorded. Describe it with record_progress.");
        }
    }

    // Says why the tests do not show a fix, although the latest run of every test passed; null when they show one.
    // A fix takes three steps in this order: a test fails, the task changes the code, and the same test passes in a run of every test.
    private static string? explainMissingFix(CodingSession session, List<string> failed)
    {
        var failedLater = LaterFailures(session);

        if (failedLater.Count > 0)
        {
            return
                $"The last run of every test passed, but a later run with a filter failed: {name(failedLater)}. A success before a failure does not prove that the bug is fixed. Fix the cause of the failure and run every test again, without a filter.";
        }

        // One test that passes because of a change is enough.
        if (FixedTests(session).Count > 0)
        {
            return null;
        }

        var unstable = UnstableTests(session).Select(test => test.Name).Distinct(StringComparer.Ordinal).ToList();

        if (unstable.Count > 0)
        {
            return
                $"These tests failed during the task and pass now, both with the same code: {name(unstable)}. A file that was written with the same content, or that got its old content back, did not change. So no fix made them pass, and their result depends on something else, such as the order of the tests or a state that another test leaves behind. Fix the cause and run every test again. If the fix was there before they failed, show what it does: take it out, run the test so that it fails, put it back, and run every test.";
        }

        if (session.PassedTests.Count == 0)
        {
            return "The last test run did not report the names of its tests, so it cannot be shown that a failing test passes now.";
        }

        var namedAgain = failed.Where(session.PassedTests.Contains).ToList();

        return namedAgain.Count == 0
            ? $"None of the tests that failed during the task passes in the last test run: {name(failed)}. The fix must make the reproducing test pass, and the test must stay."
            : $"No test that failed during the task can be identified in the last test run. A test of the same name passes, but nothing shows that it is the one that failed: {name(namedAgain)}. Put a test case back that was changed or removed. If none was, reproduce the bug again: run the test without the fix, so that it fails, and then run every test with the fix, both times with the same target. A test method without arguments can always be told from the others.";
    }

    // The tests that passed after their last failure.
    private static IEnumerable<TestIdentity> testsThatPassAgain(CodingSession session)
    {
        var laterRuns = runsAfterTheLatestCompleteRun(session).ToList();

        return session.TestRuns
            .SelectMany(run => run.FailedIdentities)
            .Distinct()
            .Where(test => session.PassedIdentities.Contains(test) && !laterRuns.Exists(run => mayHaveFailed(test, run)));
    }

    // A test that failed with the code that is there now does not pass because of a change, also when it failed with other code in between.
    // Only a fix that is taken out and put back shows then what it does: every test passes with it, and after that the test fails without it.
    private static bool passesBecauseOfAChange(TestIdentity test, CodingSession session)
    {
        var runs = session.TestRuns.ToList();
        var latest = runs.Last(run => run.Filter.Length == 0);
        var failureWithThisCode = runs.FindLastIndex(run => mayHaveFailed(test, run) && !session.HasChangedSince(run));

        return failureWithThisCode < 0
            || runs
                .Skip(failureWithThisCode + 1)
                .SkipWhile(run => !run.Succeeded || run.Filter.Length > 0 || run.Target != latest.Target || session.HasChangedSince(run))
                .Any(run => mayHaveFailed(test, run));
    }

    // Every later run is a filtered one. It does not replace what the run of every test says, and it can contradict it.
    private static IEnumerable<TestRunRecord> runsAfterTheLatestCompleteRun(CodingSession session) =>
        session.TestRuns.Reverse().TakeWhile(run => run.Filter.Length > 0).Reverse();

    // A run that knows a failed test by its name alone can mean this test, unless the run says which test the name stands for.
    private static bool mayHaveFailed(TestIdentity test, TestRunRecord run) =>
        run.FailedIdentities.Contains(test)
        || (run.FailedTests.Contains(test.Name) && run.FailedIdentities.All(failed => failed.Name != test.Name));

    // A run that executed no test, or that failed without naming one, does not say what became of the tests that failed before.
    private static bool repeats(TestRunRecord later, TestRunRecord run) =>
        (later.Succeeded || later.FailedTests.Count > 0)
        && later.Target == run.Target
        && (later.Filter.Length == 0 || later.Filter == run.Filter);

    // Every test that failed under the name has to be one that passes now. Another test of the name proves nothing.
    private static bool passesNow(string test, TestRunRecord run, CodingSession session) =>
        run.FailedIdentities.Any(failed => failed.Name == test)
        && run.FailedIdentities.Where(failed => failed.Name == test).All(session.PassedIdentities.Contains);

    private static string name(IReadOnlyList<string> items) =>
        items.Count <= maxNamedItems
            ? string.Join(", ", items)
            : $"{string.Join(", ", items.Take(maxNamedItems))} and {items.Count - maxNamedItems} more";
}
