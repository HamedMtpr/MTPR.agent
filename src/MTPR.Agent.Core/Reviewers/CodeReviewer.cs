using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Analyzes code changes to identify quality issues, test coverage gaps, potential regressions, and architectural violations.
/// </summary>
public sealed class CodeReviewer(
    IGitAnalyzer gitAnalyzer,
    IGitDiffAnalyzer gitDiffAnalyzer,
    ICodeQualityAnalyzer codeQualityAnalyzer,
    ICoverageAnalyzer coverageAnalyzer) : ICodeReviewer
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
        await analyzeCodeQuality(issues, session, workspaceRoot, cancellationToken);
        await analyzeTestCoverage(issues, session, workspaceRoot, cancellationToken);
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

                // Analyze actual diff content
                await analyzeDiffContentAsync(issues, workspaceRoot, cancellationToken);
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Git analysis failure does not block the review
        }
    }

    private async Task analyzeDiffContentAsync(
        List<ReviewIssue> issues,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        try
        {
            var diffs = await gitDiffAnalyzer.AnalyzeDiffAsync(workspaceRoot, null, cancellationToken);

            var totalAdded = diffs.Sum(d => d.AddedLines);
            var totalDeleted = diffs.Sum(d => d.DeletedLines);

            if (totalAdded > 500)
            {
                issues.Add(
                    new ReviewIssue(
                        ReviewSeverity.Warning,
                        ReviewCategory.CodeQuality,
                        $"{totalAdded} lines added in this change. Consider breaking large changes into smaller increments."));
            }

            // Check for deleted files without corresponding tests
            var deletedProductionFiles = diffs
                .Where(d => d.ChangeType == Models.Repositories.FileChangeType.Deleted
                            && isSourceFile(d.Path)
                            && !isTestFile(d.Path))
                .ToList();

            if (deletedProductionFiles.Count > 0)
            {
                issues.Add(
                    new ReviewIssue(
                        ReviewSeverity.Info,
                        ReviewCategory.Architecture,
                        $"{deletedProductionFiles.Count} production file(s) deleted. Verify that corresponding tests are also removed or updated."));
            }

            // Check for large individual file changes
            foreach (var diff in diffs.Where(d => d.AddedLines + d.DeletedLines > 200))
            {
                issues.Add(
                    new ReviewIssue(
                        ReviewSeverity.Info,
                        ReviewCategory.CodeQuality,
                        $"Large change in '{diff.Path}': {diff.AddedLines} additions, {diff.DeletedLines} deletions."));
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Diff analysis failure does not block the review
        }
    }

    private async Task analyzeCodeQuality(List<ReviewIssue> issues, CodingSession session, string workspaceRoot, CancellationToken cancellationToken)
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

        // Perform deep code quality analysis on changed production files
        if (productionFiles.Count > 0)
        {
            try
            {
                var qualityIssues = await codeQualityAnalyzer.AnalyzeAsync(
                    workspaceRoot,
                    productionFiles,
                    cancellationToken);

                foreach (var qualityIssue in qualityIssues)
                {
                    var severity = qualityIssue.Severity switch
                    {
                        Models.Repositories.CodeQualitySeverity.Error => ReviewSeverity.Error,
                        Models.Repositories.CodeQualitySeverity.Warning => ReviewSeverity.Warning,
                        _ => ReviewSeverity.Info
                    };

                    issues.Add(
                        new ReviewIssue(
                            severity,
                            ReviewCategory.CodeQuality,
                            $"{qualityIssue.FilePath}:{qualityIssue.LineNumber} - {qualityIssue.Description}"));
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Code quality analysis failure does not block the review
            }
        }
    }

    private async Task analyzeTestCoverage(List<ReviewIssue> issues, CodingSession session, string workspaceRoot, CancellationToken cancellationToken)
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

        // Analyze coverage reports if available
        await analyzeCoverageReportsAsync(issues, workspaceRoot, cancellationToken);
    }

    private async Task analyzeCoverageReportsAsync(
        List<ReviewIssue> issues,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        try
        {
            // Look for coverage reports in common locations
            var coverageReportPaths = new[]
            {
                Path.Combine(workspaceRoot, "coverage.cobertura.xml"),
                Path.Combine(workspaceRoot, "TestResults", "coverage.cobertura.xml"),
                Path.Combine(workspaceRoot, "TestResults", "coverage.cobertura-1-*.xml"),
                "coverage.cobertura-*.xml"  // Filename-only pattern to test null-coalescing
            };

            foreach (var pattern in coverageReportPaths)
            {
                var dir = Path.GetDirectoryName(pattern);
                var matchingFiles = pattern.Contains('*')
                    ? Directory.GetFiles(string.IsNullOrEmpty(dir) ? workspaceRoot : dir, Path.GetFileName(pattern))
                    : [pattern];

                foreach (var reportPath in matchingFiles.Where(File.Exists))
                {
                    var coverage = await coverageAnalyzer.AnalyzeAsync(reportPath, cancellationToken);

                    if (coverage == null)
                    {
                        continue;
                    }

                    // Check overall coverage
                    if (coverage.LineRate < 0.8)
                    {
                        issues.Add(
                            new ReviewIssue(
                                ReviewSeverity.Warning,
                                ReviewCategory.TestCoverage,
                                $"Line coverage is {coverage.LineRate:P1} ({coverage.LinesCovered}/{coverage.LinesValid} lines). Target is 80% or higher."));
                    }

                    if (coverage.BranchRate < 0.8)
                    {
                        issues.Add(
                            new ReviewIssue(
                                ReviewSeverity.Warning,
                                ReviewCategory.TestCoverage,
                                $"Branch coverage is {coverage.BranchRate:P1} ({coverage.BranchesCovered}/{coverage.BranchesValid} branches). Target is 80% or higher."));
                    }

                    // Check for packages with low coverage
                    foreach (var package in coverage.Packages.Where(p => p.LineRate < 0.8))
                    {
                        issues.Add(
                            new ReviewIssue(
                                ReviewSeverity.Info,
                                ReviewCategory.TestCoverage,
                                $"Package '{package.Name}' has {package.LineRate:P1} line coverage. Consider adding more tests."));
                    }

                    // Check for classes with zero coverage
                    foreach (var package in coverage.Packages)
                    {
                        foreach (var cls in package.Classes.Where(c => c.LineRate == 0))
                        {
                            issues.Add(
                                new ReviewIssue(
                                    ReviewSeverity.Warning,
                                    ReviewCategory.TestCoverage,
                                    $"Class '{cls.Name}' in '{cls.Filename}' has no test coverage."));
                        }
                    }

                    // Only analyze the first matching report
                    return;
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Coverage analysis failure does not block the review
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
