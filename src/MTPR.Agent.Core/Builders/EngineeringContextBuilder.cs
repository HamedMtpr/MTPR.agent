using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Adds what an engineering task needs to the instructions of its run: the workflow of its kind, its target, the baseline of its tests,
/// and, for a task that is continued, what the earlier run left behind. A task of another type gets no context.
/// </summary>
/// <param name="session">The state of the task.</param>
/// <param name="requirePullRequest">Whether the task can only be completed after a pull request was prepared.</param>
/// <param name="verifyChange">Whether the agent is offered <c>verify_change</c>, which takes the target of the task as well.</param>
public sealed class EngineeringContextBuilder(CodingSession session, bool requirePullRequest = false, bool verifyChange = false) : IContextBuilder
{
    private const int maxListedFiles = 30;
    private const int maxListedTests = 10;
    private const int maxOutcomeCharacters = 600;

    /// <inheritdoc />
    public Task<string> BuildAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);

        if (task is not EngineeringTask engineering)
        {
            return Task.FromResult(string.Empty);
        }

        string[] blocks =
        [
            describeTask(engineering),
            EngineeringWorkflow.Describe(engineering.Kind),
            session.EarlierOutcome is { } outcome ? describeEarlierRun(outcome) : string.Empty
        ];

        return Task.FromResult(string.Join($"{Environment.NewLine}{Environment.NewLine}", blocks.Where(block => block.Length > 0)));
    }

    private string describeTask(EngineeringTask task)
    {
        List<string> lines = [];

        if (task.Kind != EngineeringTaskKind.General)
        {
            lines.Add($"Engineering task of the kind '{EngineeringWorkflow.NameOf(task.Kind)}'.");
        }

        if (task.Target.Length > 0)
        {
            lines.Add(verifyChange
                ? $"The target of the task is '{task.Target}'. Pass it as the target of build_project, run_tests and verify_change."
                : $"The target of the task is '{task.Target}'. Pass it as the target of build_project and run_tests.");
        }

        if (EngineeringEvidence.NeedsBaseline(task.Kind) && EngineeringEvidence.BaselineOf(session) is { } baseline)
        {
            var tests = baseline.Target.Length == 0 ? "the whole workspace" : $"'{baseline.Target}'";

            lines.Add(baseline.Succeeded
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"Before the first change {baseline.TestCount} test(s) of {tests} passed. That run is the baseline of the task: completion compares it with a run of the same tests.")
                : "Before the first change the tests failed, so the task has no baseline of passing tests.");
        }

        if (requirePullRequest)
        {
            lines.Add("Completion needs a pull request: prepare it with prepare_pull_request after the last test run and the review.");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private string describeEarlierRun(string outcome)
    {
        var files = session.ChangedPaths.Where(path => path.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        var failedTests = session.TestRuns.SelectMany(run => run.FailedTests).Distinct(StringComparer.Ordinal).ToList();
        var builder = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"The task is continued. An earlier run worked on it. {ContextText.Shorten(outcome, maxOutcomeCharacters)}")
            .AppendLine("The conversation of that run is gone. This is what it left:");

        if (session.Plan.Count == 0)
        {
            builder.AppendLine("No plan was recorded.");
        }
        else
        {
            builder.AppendLine("Plan:");

            foreach (var step in session.Plan)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"- [{nameOf(step.Status)}] {step.Description}");
            }
        }

        builder.AppendLine(session.ProgressNotes.Length == 0
            ? "No progress notes were recorded."
            : $"Progress notes:{Environment.NewLine}{session.ProgressNotes}");
        builder.AppendLine(files.Count == 0
            ? "No file was changed."
            : string.Create(CultureInfo.InvariantCulture, $"Changed files ({files.Count}): {list(files, maxListedFiles)}"));

        if (failedTests.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"Tests that failed during the task: {list(failedTests, maxListedTests)}");
        }

        if (session.PackageUpgrades.Count > 0)
        {
            var upgrades = session.PackageUpgrades.Select(upgrade => $"{upgrade.Name} {upgrade.FromVersion} -> {upgrade.ToVersion}");

            builder.AppendLine(CultureInfo.InvariantCulture, $"Package versions changed: {string.Join(", ", upgrades)}");
        }

        return builder
            .AppendLine("The files may have changed since then: look at the state of the work with git status and read_file before you continue.")
            .Append("The build, test and review results of the earlier run are not kept, so build, test and review again before completion.")
            .ToString();
    }

    private static string nameOf(PlanStepStatus status) =>
        status switch
        {
            PlanStepStatus.Done => "done",
            PlanStepStatus.InProgress => "in progress",
            _ => "pending"
        };

    private static string list(List<string> items, int limit) =>
        items.Count <= limit
            ? string.Join(", ", items)
            : string.Create(CultureInfo.InvariantCulture, $"{string.Join(", ", items.Take(limit))} and {items.Count - limit} more");
}
