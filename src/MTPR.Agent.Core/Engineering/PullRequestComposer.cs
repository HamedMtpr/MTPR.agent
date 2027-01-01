using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Writes the description of a pull request for the changes of a task. The agent supplies the title and the summary;
/// everything else comes from what the tools recorded and from Git, so the description reports what was verified and not what was claimed.
/// </summary>
internal static class PullRequestComposer
{
    private const int maxTaskCharacters = 1_500;
    private const int maxListedFiles = 50;
    private const int maxListedTests = 10;

    public static PullRequestDraft Compose(string title, string summary, CodingSession session, PullRequestFacts facts)
    {
        var builder = new StringBuilder();

        section(builder, "Summary").AppendLine(summary);
        section(builder, "Task").AppendLine(describeTask(session));
        appendChanges(builder, facts);
        appendPlan(builder, session);
        appendVerification(builder, session);

        if (session.ProgressNotes.Length > 0)
        {
            section(builder, "Notes").AppendLine(session.ProgressNotes);
        }

        if (facts.UncommittedFiles > 0)
        {
            builder
                .AppendLine()
                .AppendLine(
                    CultureInfo.InvariantCulture,
                    $"> **Not committed:** {facts.UncommittedFiles} file(s) have changes that are not committed. Commit them before the pull request is opened.");
        }

        return new(title, builder.ToString().TrimEnd());
    }

    private static StringBuilder section(StringBuilder builder, string heading)
    {
        if (builder.Length > 0)
        {
            builder.AppendLine();
        }

        return builder.AppendLine(CultureInfo.InvariantCulture, $"## {heading}").AppendLine();
    }

    private static string describeTask(CodingSession session)
    {
        var description = ContextText.Shorten(session.TaskRequirements.Trim(), maxTaskCharacters);

        return session.TaskKind == EngineeringTaskKind.General
            ? description
            : $"{capitalize(EngineeringWorkflow.NameOf(session.TaskKind))}: {description}";
    }

    private static void appendChanges(StringBuilder builder, PullRequestFacts facts)
    {
        section(builder, "Changes")
            .Append(CultureInfo.InvariantCulture, $"Branch `{facts.Branch}`, {facts.Commits.Count} commit(s) since the start of the task.")
            .AppendLine(facts.Statistics.Length == 0 ? string.Empty : $" {capitalize(facts.Statistics)}.");

        if (facts.Files.Count > 0)
        {
            builder.AppendLine();
        }

        foreach (var (path, change) in facts.Files.Take(maxListedFiles))
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- `{path}` ({change})");
        }

        if (facts.Files.Count > maxListedFiles)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- and {facts.Files.Count - maxListedFiles} more files");
        }

        if (facts.Commits.Count > 0)
        {
            builder.AppendLine().AppendLine("### Commits").AppendLine();

            foreach (var commit in facts.Commits)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"- {commit}");
            }
        }
    }

    private static void appendPlan(StringBuilder builder, CodingSession session)
    {
        if (session.Plan.Count == 0)
        {
            return;
        }

        section(builder, "Plan");

        foreach (var step in session.Plan)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- [{(step.Status == PlanStepStatus.Done ? 'x' : ' ')}] {step.Description}");
        }
    }

    private static void appendVerification(StringBuilder builder, CodingSession session)
    {
        section(builder, "Verification")
            .AppendLine(CultureInfo.InvariantCulture, $"- Build: {nameOf(session.Build)}")
            .AppendLine(CultureInfo.InvariantCulture, $"- Tests: {nameOf(session.Tests)}, {session.TestCount} executed");

        // A filtered run does not replace the run of every test, so the line above still says that the tests passed.
        var failedLater = EngineeringEvidence.LaterFailures(session);

        if (failedLater.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Failed after that run: {list([.. failedLater.Select(name => $"`{name}`")])}");
        }

        // Neither does the run of every test of one project say anything about the tests of another one that failed before.
        var (failedTests, failedTargets) = EngineeringEvidence.OtherFailures(session);

        if (failedTests.Count + failedTargets.Count > 0)
        {
            var failures = failedTests.Select(name => $"`{name}`").Concat(failedTargets.Select(describeTests));

            builder.AppendLine(CultureInfo.InvariantCulture, $"- Failed in another run with the same code: {list([.. failures])}");
        }

        if (EngineeringEvidence.BaselineOf(session) is { Succeeded: true } baseline)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Baseline: {baseline.TestCount} test(s) passed before the first change");
        }

        appendTests(builder, "Failed during the task and pass now", EngineeringEvidence.FixedTests(session));

        // No change made these tests pass, so the reader has to know that their result can be another one the next time.
        appendTests(builder, "Failed and passed with the same code", EngineeringEvidence.UnstableTests(session));

        var upgrades = EngineeringEvidence.Upgrades(session).Select(upgrade => $"{upgrade.Name} {upgrade.FromVersion} → {upgrade.ToVersion}").ToList();

        if (upgrades.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Package upgrades: {string.Join(", ", upgrades)}");
        }

        builder.AppendLine(CultureInfo.InvariantCulture, $"- Code review: {describeReview(session.Review)}");
    }

    private static void appendTests(StringBuilder builder, string label, IReadOnlyList<TestIdentity> tests)
    {
        if (tests.Count > 0)
        {
            builder.AppendLine(
                CultureInfo.InvariantCulture,
                $"- {label}: {list([.. tests.GroupBy(test => test.Name, StringComparer.Ordinal).Select(nameOf)])}");
        }
    }

    private static string describeReview(ReviewReport? review)
    {
        if (review is null)
        {
            return "not performed for the current changes";
        }

        if (review.IncompleteReasons is { Count: > 0 } reasons)
        {
            return string.Create(CultureInfo.InvariantCulture, $"incomplete, {reasons.Count} reason(s)");
        }

        var errors = review.Issues.Count(issue => issue.Severity == ReviewSeverity.Error);
        var others = review.Issues.Count - errors;
        var blocking = errors == 0 ? "no blocking issue" : string.Create(CultureInfo.InvariantCulture, $"{errors} blocking issue(s)");

        return others == 0 ? blocking : string.Create(CultureInfo.InvariantCulture, $"{blocking}, {others} warning(s) and note(s)");
    }

    private static string list(List<string> tests) =>
        tests.Count <= maxListedTests
            ? string.Join(", ", tests)
            : string.Create(CultureInfo.InvariantCulture, $"{string.Join(", ", tests.Take(maxListedTests))} and {tests.Count - maxListedTests} more");

    private static string describeTests(string target) => target.Length == 0 ? "the tests of the whole workspace" : $"the tests of `{target}`";

    // Two tests of one name would read like the same test twice, so the name stands there once with their number.
    private static string nameOf(IGrouping<string, TestIdentity> tests)
    {
        var count = tests.Count();

        return count == 1 ? $"`{tests.Key}`" : string.Create(CultureInfo.InvariantCulture, $"`{tests.Key}` ({count} tests)");
    }

    private static string nameOf(VerificationState state) =>
        state switch
        {
            VerificationState.Passed => "passed",
            VerificationState.Failed => "failed",
            _ => "not run since the last change"
        };

    private static string capitalize(string text) => $"{char.ToUpperInvariant(text[0])}{text[1..]}";
}
