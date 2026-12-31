using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Requires a successful build and a successful test run after the last change,
/// and a target that contains every changed path.
/// </summary>
/// <remarks>
/// However a path is written, the file system of the workspace says which file it names. So the build and the tests may write their target in two
/// ways, and two projects whose names differ only in the case of a letter are two targets where the file system keeps them apart.
/// </remarks>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="solutionParser">Reads the projects of a solution target.</param>
/// <param name="projectParser">Project parser retained for compatibility.</param>
/// <param name="compiledSourceEvaluator">Evaluates source membership; source changes cannot be verified without it.</param>
/// <param name="reviewInputCollector">Collects current changes to verify that review input remains current.</param>
public sealed class VerifiedChangesCompletionCriteria(
    string workspaceRoot,
    ISolutionParser solutionParser,
    IProjectParser projectParser,
    ICompiledSourceEvaluator? compiledSourceEvaluator = null,
    IReviewChangeInputCollector? reviewInputCollector = null) : ICompletionCriteria
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetUnmetAsync(CodingSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);

        List<string> unmet = [];

        add(unmet, "build", session.Build);
        add(unmet, "tests", session.Tests);

        if (session.Review is null)
        {
            unmet.Add("The code must be reviewed before completion. Use the 'review_code' tool.");
        }
        else if (session.Review.IncompleteReasons is { Count: > 0 })
        {
            unmet.Add($"The code review is incomplete: {string.Join("; ", session.Review.IncompleteReasons)}");
        }

        if (session.Review is not null && session.Review.Issues.Any(i => i.Severity == ReviewSeverity.Error))
        {
            var errorCount = session.Review.Issues.Count(i => i.Severity == ReviewSeverity.Error);
            unmet.Add($"The code review found {errorCount} error(s) that must be resolved before completion.");
        }

        if (session.Tests == VerificationState.Passed && session.TestCount == 0)
        {
            unmet.Add("The test run must execute at least one test.");
        }

        if (session.Build == VerificationState.Passed
            && session.Tests == VerificationState.Passed
            && !new PathIdentity(workspaceRoot).AreOne(session.BuildTarget, session.TestTarget))
        {
            unmet.Add(
                $"The tests ran on '{displayTarget(session.TestTarget)}' but the build covered '{displayTarget(session.BuildTarget)}'. Build and test the same target.");
        }

        if (session.Review is not null && reviewInputCollector is not null && session.Review.ChangeInput is null)
        {
            unmet.Add("The review does not contain a verifiable change input. Review the changes again.");
        }

        if (unmet.Count == 0)
        {
            await addUncoveredAsync(unmet, session, cancellationToken);
        }

        if (session.Review?.ChangeInput is { } reviewedInput && reviewInputCollector is not null)
        {
            try
            {
                var current = await reviewInputCollector.CollectAsync(workspaceRoot, cancellationToken);
                if (current.StagedDiff != reviewedInput.StagedDiff || current.WorkingTreeDiff != reviewedInput.WorkingTreeDiff
                    || current.CommittedDiff != reviewedInput.CommittedDiff || !current.UntrackedFiles.SequenceEqual(reviewedInput.UntrackedFiles))
                {
                    unmet.Add("The workspace changes differ from the reviewed input. Review the changes again.");
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                unmet.Add("The reviewed workspace state could not be verified. Review the changes again.");
            }
        }

        return unmet;
    }

    private async Task addUncoveredAsync(List<string> unmet, CodingSession session, CancellationToken cancellationToken)
    {
        if (session.ChangedPaths.Count == 0)
        {
            return;
        }

        var target = session.BuildTarget.Length > 0 ? new PathIdentity(workspaceRoot).Of(session.BuildTarget) : findDefaultTarget();
        if (target is null)
        {
            unmet.Add(
                "The workspace root does not contain exactly one solution or project file, so the default build target is ambiguous. Build and test an explicit target that contains the changed paths.");
            return;
        }

        IReadOnlySet<string>? compiledSources = null;
        if (session.ChangedPaths.Any(isSource))
        {
            if (compiledSourceEvaluator is null)
            {
                unmet.Add("MSBuild source membership cannot be verified because no evaluator is configured.");
                return;
            }

            if (RepositoryPath.IsSolution(target))
            {
                unmet.Add("MSBuild source membership for solution targets is not available. Build and test an explicit project target.");
                return;
            }

            var before = WorkspaceSnapshot.Capture(workspaceRoot);
            if (before is null)
            {
                session.RecordChange();
                unmet.Add("The workspace could not be inspected before MSBuild evaluation.");
                return;
            }

            try
            {
                compiledSources = await compiledSourceEvaluator.EvaluateAsync(workspaceRoot, target, cancellationToken);
            }
            finally
            {
                var after = WorkspaceSnapshot.Capture(workspaceRoot);
                if (after is null)
                {
                    session.RecordChange();
                }
                else
                {
                    foreach (var changed in before.FindChanges(after))
                    {
                        session.RecordChange(changed);
                    }
                }
            }

            if (session.Build != VerificationState.Passed || session.Tests != VerificationState.Passed)
            {
                unmet.Add("MSBuild evaluation changed the workspace. Build and test again.");
                return;
            }

            if (compiledSources is null)
            {
                unmet.Add("MSBuild source membership could not be evaluated or was denied. Approve evaluation and retry.");
                return;
            }
        }

        // What the task changed, what MSBuild compiles and what a solution refers to is written by different hands. Only its place says whether it is one file.
        var places = new PathIdentity(workspaceRoot);
        var scope = await getScopeAsync(places, target, compiledSources, cancellationToken);
        var uncovered = await scope.FindUncoveredAsync(session.ChangedPaths.Select(places.Of).Distinct(), cancellationToken);

        if (uncovered.Count > 0)
        {
            unmet.Add(
                $"The target '{target}' does not cover the changed paths: {string.Join(", ", uncovered.Select(displayPath))}. Build and test a target that contains them; unknown locations require manual verification.");
        }
    }

    private string? findDefaultTarget()
    {
        if (!Directory.Exists(workspaceRoot))
        {
            return null;
        }

        var candidates = Directory.
            EnumerateFiles(workspaceRoot).
            Select(Path.GetFileName).
            Where(name => RepositoryPath.IsSolution(name!) || RepositoryPath.IsProject(name!)).
            ToList();

        return candidates.Count == 1 ? candidates[0] : null;
    }

    private async Task<TargetScope> getScopeAsync(
        PathIdentity places, string target, IReadOnlySet<string>? compiledSources, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projectParser);
        if (!RepositoryPath.IsSolution(target))
        {
            return new(workspaceRoot, [target], solutionDirectory: null, compiledSources?.Select(places.Of).ToHashSet(StringComparer.Ordinal));
        }

        // No sources are evaluated for a solution, so what it covers follows from its projects alone.
        var solution = await solutionParser.ParseAsync(workspaceRoot, target, cancellationToken);

        return new(workspaceRoot, [.. solution.Projects.Select(places.Of)], RepositoryPath.DirectoryOf(target));
    }

    private static bool isSource(string path) =>
        new[] { ".cs", ".fs", ".vb" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static string displayPath(string path) => path.Length > 0 ? path : "(unknown location)";

    private static string displayTarget(string target) => target.Length > 0 ? target : "the whole workspace";

    private static void add(List<string> unmet, string name, VerificationState state)
    {
        if (state != VerificationState.Passed)
        {
            unmet.Add($"The {name} must pass after the last change (current state: {state}).");
        }
    }
}
