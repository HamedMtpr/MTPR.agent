using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// Expects a file of the workspace to exist with a content, or not to exist.
/// </summary>
internal sealed record FileCheck : ScenarioCheck
{
    /// <summary>
    /// Gets the path of the file, relative to the workspace root.
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the file is expected to exist.
    /// </summary>
    public bool Exists { get; init; } = true;

    /// <summary>
    /// Gets the texts that the file has to contain. Line ends are compared as line feeds.
    /// </summary>
    public IReadOnlyList<string> Contains { get; init; } = [];

    /// <summary>
    /// Gets the texts that the file must not contain.
    /// </summary>
    public IReadOnlyList<string> Lacks { get; init; } = [];

    /// <inheritdoc />
    protected override string DefaultName => $"file {Path}";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario)
    {
        if (string.IsNullOrWhiteSpace(Path) || System.IO.Path.IsPathRooted(Path))
        {
            return "needs the path of a file, relative to the workspace.";
        }

        return !Exists && Contains.Count + Lacks.Count > 0 ? "expects a content of a file that must not exist." : null;
    }

    /// <inheritdoc />
    public override async Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        var file = System.IO.Path.Combine(context.Layout.Workspace, Path);

        if (!File.Exists(file))
        {
            return Outcome(!Exists, $"The file '{Path}' does not exist.");
        }

        if (!Exists)
        {
            return Outcome(false, $"The file '{Path}' exists, and the check expects that it does not.");
        }

        var text = Texts.WithLineFeeds(await File.ReadAllTextAsync(file, cancellationToken));
        var missing = Contains.Where(expected => !text.Contains(Texts.WithLineFeeds(expected), StringComparison.Ordinal)).ToList();
        var unwanted = Lacks.Where(unexpected => text.Contains(Texts.WithLineFeeds(unexpected), StringComparison.Ordinal)).ToList();

        if (missing.Count > 0)
        {
            return Outcome(false, $"The file '{Path}' does not contain {Texts.Quote(missing)}.");
        }

        return unwanted.Count > 0
            ? Outcome(false, $"The file '{Path}' still contains {Texts.Quote(unwanted)}.")
            : Outcome(true, $"The file '{Path}' has the expected content.");
    }
}
