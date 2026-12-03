using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Analyzes code changes to identify quality issues, test coverage gaps, potential regressions, and architectural violations.
/// </summary>
public sealed class CodeReviewer(IGitAnalyzer gitAnalyzer) : ICodeReviewer
{
    /// <inheritdoc />
    public async Task<ReviewReport> ReviewAsync(
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        var issues = new List<ReviewIssue>();

        await analyzeChangesAsync(issues, session, workspaceRoot, cancellationToken);
        analyzeCodeQuality(issues, session);
        analyzeTestCoverage(issues, session);
        analyzeArchitecture(issues, session);

        var summary = generateSummary(issues);

        return new ReviewReport(issues, summary);
    }

    private async Task analyzeChangesAsync(
        List<ReviewIssue> issues,
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        if (session.ChangedPaths.Count == 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.CodeQuality,
                    "No changes were recorded during the task."));
            return;
        }

        var unknownLocations = session.ChangedPaths.Count(p => p.Length == 0);
        if (unknownLocations > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.CodeQuality,
                    $"{unknownLocations} change(s) have unknown locations and cannot be verified."));
        }

        try
        {
            var status = await gitAnalyzer.AnalyzeAsync(workspaceRoot, cancellationToken);
            if (status.IsRepository && !status.IsClean)
            {
                issues.Add(
                    new ReviewIssue(
                        ReviewSeverity.Info,
                        ReviewCategory.CodeQuality,
                        "Uncommitted changes remain in the workspace."));
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Git analysis failure does not block the review
        }
    }

    private static void analyzeCodeQuality(List<ReviewIssue> issues, CodingSession session)
    {
        var sourceChanges = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isSourceFile(p))
            .ToList();

        if (sourceChanges.Count == 0)
        {
            return;
        }

        // Check for suspicious patterns in changed files
        var testFiles = sourceChanges.Where(p => isTestFile(p)).ToList();
        var productionFiles = sourceChanges.Where(p => !isTestFile(p)).ToList();

        if (productionFiles.Count > 10)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.CodeQuality,
                    $"{productionFiles.Count} production files were changed. Consider breaking the task into smaller parts."));
        }

        // Check for changes in both production and test files
        if (productionFiles.Count > 0 && testFiles.Count == 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.TestCoverage,
                    "Production code was changed but no test files were modified."));
        }
    }

    private static void analyzeTestCoverage(List<ReviewIssue> issues, CodingSession session)
    {
        if (session.Tests != VerificationState.Passed)
        {
            return;
        }

        if (session.TestCount == 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Error,
                    ReviewCategory.TestCoverage,
                    "No tests were executed. The changes cannot be verified."));
            return;
        }

        if (session.TestCount < 3)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.TestCoverage,
                    $"Only {session.TestCount} test(s) executed. Consider adding more tests for better coverage."));
        }
    }

    private static void analyzeArchitecture(List<ReviewIssue> issues, CodingSession session)
    {
        var changedFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0)
            .ToList();

        if (changedFiles.Count == 0)
        {
            return;
        }

        // Check for mixing concerns
        var hasAbstractions = changedFiles.Any(p => p.Contains("/Abstractions/", StringComparison.OrdinalIgnoreCase));
        var hasImplementations = changedFiles.Any(p =>
            !p.Contains("/Abstractions/", StringComparison.OrdinalIgnoreCase)
            && !isTestFile(p)
            && isSourceFile(p));

        if (hasAbstractions && hasImplementations)
        {
            var abstractionFiles = changedFiles
                .Where(p => p.Contains("/Abstractions/", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (abstractionFiles.Count > 2)
            {
                issues.Add(
                    new ReviewIssue(
                        ReviewSeverity.Warning,
                        ReviewCategory.Architecture,
                        $"{abstractionFiles.Count} abstraction(s) were changed along with implementations. Verify interface stability."));
            }
        }

        // Check for changes in multiple architectural layers
        var layers = changedFiles
            .Select(p => extractLayer(p))
            .Where(l => l != null)
            .Distinct()
            .ToList();

        if (layers.Count > 3)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.Architecture,
                    $"Changes span {layers.Count} architectural layers. Verify the change is cohesive."));
        }
    }

    private static string generateSummary(List<ReviewIssue> issues)
    {
        if (issues.Count == 0)
        {
            return "No issues found. The changes look good.";
        }

        var errors = issues.Count(i => i.Severity == ReviewSeverity.Error);
        var warnings = issues.Count(i => i.Severity == ReviewSeverity.Warning);
        var infos = issues.Count(i => i.Severity == ReviewSeverity.Info);

        var parts = new List<string>();
        if (errors > 0)
        {
            parts.Add($"{errors} error(s)");
        }
        if (warnings > 0)
        {
            parts.Add($"{warnings} warning(s)");
        }
        if (infos > 0)
        {
            parts.Add($"{infos} info(s)");
        }

        var summary = $"Found {string.Join(", ", parts)}.";

        if (errors > 0)
        {
            summary += " The changes must be revised before completion.";
        }
        else if (warnings > 0)
        {
            summary += " Review the warnings and address them if necessary.";
        }

        return summary;
    }

    private static bool isSourceFile(string path)
    {
        var extension = Path.GetExtension(path);
        return extension is ".cs" or ".fs" or ".vb";
    }

    private static bool isTestFile(string path) =>
        path.Contains(".Tests", StringComparison.OrdinalIgnoreCase)
        || path.Contains("/Tests/", StringComparison.OrdinalIgnoreCase)
        || path.Contains("Test", StringComparison.OrdinalIgnoreCase);

    private static string? extractLayer(string path)
    {
        var segments = path.Split('/', '\\');
        return segments.FirstOrDefault(s =>
            s.EndsWith("Abstractions", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Models", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Tools", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Analyzers", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Parsers", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Runners", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Policies", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("Factories", StringComparison.OrdinalIgnoreCase));
    }
}
