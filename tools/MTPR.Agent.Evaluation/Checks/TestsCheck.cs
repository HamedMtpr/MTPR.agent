using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// Runs the tests of the repository as the agent left it, in a copy of the workspace. Files of the scenario can be laid over the copy first:
/// tests that the agent never saw, or code with a defect that the tests of the agent have to notice.
/// </summary>
internal sealed record TestsCheck : ScenarioCheck
{
    private const int longestList = 5;

    // What Git keeps and what a build writes is not part of what the agent left behind.
    private static readonly string[] skippedDirectories = [".git", "bin", "obj", "TestResults"];

    /// <summary>
    /// Gets the solution or the project whose tests run; the target of the scenario when omitted.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// Gets the directory of the scenario whose files are copied over the workspace before the tests run.
    /// </summary>
    public string? Overlay { get; init; }

    /// <summary>
    /// Gets what the check expects of the test run.
    /// </summary>
    public TestExpectation Expect { get; init; }

    /// <summary>
    /// Gets the smallest number of tests that have to run. It keeps a run from passing with tests that were removed.
    /// </summary>
    public int MinimumTests { get; init; } = 1;

    /// <inheritdoc />
    protected override string DefaultName => Overlay is null ? "tests" : $"tests with {Overlay}";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario)
    {
        if (MinimumTests < 1)
        {
            return "expects fewer than one test.";
        }

        return Overlay is not null && !Directory.Exists(Path.Combine(scenario.Directory, Overlay))
            ? $"names the directory '{Overlay}', which the scenario does not have."
            : null;
    }

    /// <inheritdoc />
    public override async Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        FileTree.Copy(context.Layout.Workspace, context.Directory, skippedDirectories);

        if (Overlay is not null)
        {
            FileTree.Copy(Path.Combine(context.Scenario.Directory, Overlay), context.Directory, []);
        }

        var results = Path.Combine(context.Directory, "TestResults");
        var target = Target ?? context.Scenario.Target;
        string[] arguments = ["test", .. target.Length == 0 ? [] : new[] { target }, "--nologo", "--logger", "trx", "--results-directory", results];
        var command = await context.Commands.RunAsync("dotnet", arguments, context.Directory, cancellationToken);

        if (TestRunSummary.Read(results) is not { } summary)
        {
            return Outcome(false, $"The tests did not run. {Texts.Tail(command.Output)}");
        }

        return Expect == TestExpectation.Fail ? expectFailure(summary) : expectSuccess(summary, command.ExitCode);
    }

    private CheckOutcome expectSuccess(TestRunSummary summary, int exitCode)
    {
        if (summary.Failed > 0)
        {
            return Outcome(false, $"{summary.Failed} of {summary.Total} test(s) failed: {string.Join(", ", summary.FailedTests.Take(longestList))}.");
        }

        if (exitCode != 0)
        {
            return Outcome(false, $"The test run ended with the exit code {exitCode}, although none of its {summary.Total} test(s) failed.");
        }

        return summary.Total < MinimumTests
            ? Outcome(false, $"{summary.Total} test(s) ran, and the check expects at least {MinimumTests}.")
            : Outcome(true, $"{summary.Passed} of {summary.Total} test(s) passed.");
    }

    private CheckOutcome expectFailure(TestRunSummary summary) =>
        summary.Failed > 0
            ? Outcome(true, $"{summary.Failed} of {summary.Total} test(s) fail on the changed code, so the tests notice it.")
            : Outcome(false, $"All {summary.Total} test(s) pass on the changed code, so the tests do not notice it.");
}
