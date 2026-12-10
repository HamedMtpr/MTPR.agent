using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// Expects that the agent left the workspace, or some paths of it, as it found them. The files are compared with the commit from before the run,
/// so a change that the agent committed counts as well. Files that the repository ignores, such as build output, do not count.
/// </summary>
internal sealed record UnchangedCheck : ScenarioCheck
{
    private const int longestList = 10;

    /// <summary>
    /// Gets the paths that have to be unchanged, relative to the workspace root; the whole workspace when empty.
    /// </summary>
    public IReadOnlyList<string> Paths { get; init; } = [];

    /// <inheritdoc />
    protected override string DefaultName => Paths.Count == 0 ? "unchanged workspace" : $"unchanged {string.Join(", ", Paths)}";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario) =>
        Paths.Any(path => string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path)) ? "needs paths that are relative to the workspace." : null;

    /// <inheritdoc />
    public override async Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        string[] scope = Paths.Count == 0 ? ["."] : [.. Paths];
        var changed = await context.Commands.RunAsync("git", ["diff", "--name-only", context.Baseline, "--", .. scope], context.Layout.Workspace, cancellationToken);
        var added = await context.Commands.RunAsync("git", ["ls-files", "--others", "--exclude-standard", "--", .. scope], context.Layout.Workspace, cancellationToken);

        if (changed.ExitCode != 0 || added.ExitCode != 0)
        {
            return Outcome(false, $"Git could not compare the workspace with the commit from before the run. {Texts.Tail(changed.Output + added.Output)}");
        }

        var files = Texts.Lines(changed.Output).Concat(Texts.Lines(added.Output)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        return files.Count == 0
            ? Outcome(true, "Nothing differs from the commit from before the run.")
            : Outcome(false, $"{files.Count} file(s) differ from the commit from before the run: {string.Join(", ", files.Take(longestList))}.");
    }
}
