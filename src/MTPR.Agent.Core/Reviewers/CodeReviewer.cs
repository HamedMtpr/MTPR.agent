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
    ICoverageAnalyzer coverageAnalyzer,
    IIndependentReviewValidator? independentValidator = null,
    IReviewChangeInputCollector? changeInputCollector = null,
    ISubstantiveReviewer? substantiveReviewer = null) : ICodeReviewer
{
    private const int maxListedRefusedCalls = 10;
    private const int maxListedLookups = 5;

    /// <inheritdoc />
    public async Task<ReviewReport> ReviewAsync(
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        var issues = new List<ReviewIssue>();
        var incompleteReasons = new List<string>();
        ReviewChangeInput? changeInput = null;
        if (changeInputCollector is null)
        {
            incompleteReasons.Add("Change input collection is not configured.");
        }
        else
        {
            try
            {
                changeInput = await changeInputCollector.CollectAsync(workspaceRoot, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                incompleteReasons.Add($"Change input collection failed: {exception.Message}");
            }
        }

        await analyzeChangesAsync(issues, incompleteReasons, session, workspaceRoot, cancellationToken);
        await analyzeCodeQuality(issues, incompleteReasons, session, workspaceRoot, cancellationToken);
        await analyzeTestCoverage(issues, incompleteReasons, session, workspaceRoot, cancellationToken);
        analyzeArchitecture(issues, session);
        analyzeRegressionRisk(issues, session);
        analyzeAPIContracts(issues, session);
        analyzeChangeComplexity(issues, session);
        analyzeTestEffectiveness(issues, session);

        string? coverageEvidence = null;
        if (changeInput is not null)
        {
            try
            {
                coverageEvidence = CurrentCoverageEvidence.Format(session, changeInput, workspaceRoot);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                incompleteReasons.Add($"Current-run coverage is unavailable: {exception.Message}");
            }
        }

        if (substantiveReviewer is null || changeInput is null || coverageEvidence is null || string.IsNullOrWhiteSpace(session.TaskRequirements))
        {
            incompleteReasons.Add("A separate substantive reviewer has not reviewed independent change inputs.");
        }
        else
        {
            try
            {
                var verification = $"Build: {session.Build}; build target: {session.BuildTarget}; tests: {session.Tests}; test target: {session.TestTarget}; executed tests: {session.TestCount}. Calls that the host refused: {describeRefusedCalls(session)}. Current-run coverage: {coverageEvidence}. Documentation that the author looked up: {describeLookups(session)}";
                var independentIssues = await substantiveReviewer.ReviewAsync(session.TaskRequirements, changeInput, verification, cancellationToken);
                issues.AddRange(independentIssues);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                incompleteReasons.Add($"The independent review failed: {exception.Message}");
            }
        }


        // Perform independent validation if validator is available
        if (independentValidator != null)
        {
            try
            {
                issues = await independentValidator.ValidateAsync(
                    issues,
                    session,
                    workspaceRoot,
                    cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                incompleteReasons.Add("The secondary analysis failed.");
            }
        }

        var summary = generateSummary(issues);

        return new ReviewReport(issues, summary, incompleteReasons, changeInput);
    }

    // The reviewer sees the task and the changes, not the conversation of the author. Without the refused calls it takes
    // what the agent was not allowed to do for something that the agent forgot.
    private static string describeRefusedCalls(CodingSession session)
    {
        if (session.RefusedCalls.Count == 0)
        {
            return "none";
        }

        var listed = session.RefusedCalls.Take(maxListedRefusedCalls).Select(call => $"{call.Tool} {call.Arguments} ({call.Reason})");
        var more = session.RefusedCalls.Count - maxListedRefusedCalls;

        return string.Join("; ", more > 0 ? listed.Append($"and {more} more") : listed);
    }

    // A task can refer to documentation that is no part of the changes. The reviewer cannot judge such a requirement by the changes alone,
    // and a careful one says that its input is insufficient. It is given what the author found: every search with what it returned.
    private static string describeLookups(CodingSession session)
    {
        if (session.Lookups.Count == 0)
        {
            return "none";
        }

        var listed = session.Lookups.Take(maxListedLookups).Select((lookup, index) => $"[{index + 1}] {lookup.Tool} {lookup.Arguments} returned:\n{lookup.Result}");
        var more = session.Lookups.Count - maxListedLookups;

        return $"{session.Lookups.Count} search(es), each with what it returned.\n{string.Join('\n', more > 0 ? listed.Append($"and {more} more") : listed)}";
    }

    private async Task analyzeChangesAsync(
        List<ReviewIssue> issues,
        List<string> incompleteReasons,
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
            incompleteReasons.Add("Some changed paths are unknown.");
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
                await analyzeDiffContentAsync(issues, incompleteReasons, workspaceRoot, cancellationToken);
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            incompleteReasons.Add("Git status analysis failed.");
        }
    }

    private async Task analyzeDiffContentAsync(
        List<ReviewIssue> issues,
        List<string> incompleteReasons,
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
            incompleteReasons.Add("Git diff analysis failed.");
        }
    }

    private async Task analyzeCodeQuality(List<ReviewIssue> issues, List<string> incompleteReasons, CodingSession session, string workspaceRoot, CancellationToken cancellationToken)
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
                            qualityIssue.Description,
                            $"{qualityIssue.FilePath}:{qualityIssue.LineNumber}",
                            Evidence: new ReviewEvidence
                            {
                                HasStaticAnalysis = true,
                                SourceCount = 1,
                                FileLocation = qualityIssue.FilePath,
                                LineNumber = qualityIssue.LineNumber
                            }));
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                incompleteReasons.Add("Code quality analysis failed.");
            }
        }
    }

    private async Task analyzeTestCoverage(List<ReviewIssue> issues, List<string> incompleteReasons, CodingSession session, string workspaceRoot, CancellationToken cancellationToken)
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
        if (session.TestCoverage is null)
        {
            await analyzeCoverageReportsAsync(issues, incompleteReasons, workspaceRoot, cancellationToken);
        }
    }

    private async Task analyzeCoverageReportsAsync(
        List<ReviewIssue> issues,
        List<string> incompleteReasons,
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
                                $"Line coverage is {coverage.LineRate:P1} ({coverage.LinesCovered}/{coverage.LinesValid} lines). Target is 80% or higher.",
                                Evidence: coverageEvidence(reportPath)));
                    }

                    if (coverage.BranchRate < 0.8)
                    {
                        issues.Add(
                            new ReviewIssue(
                                ReviewSeverity.Warning,
                                ReviewCategory.TestCoverage,
                                $"Branch coverage is {coverage.BranchRate:P1} ({coverage.BranchesCovered}/{coverage.BranchesValid} branches). Target is 80% or higher.",
                                Evidence: coverageEvidence(reportPath)));
                    }

                    // Check for packages with low coverage
                    foreach (var package in coverage.Packages.Where(p => p.LineRate < 0.8))
                    {
                        issues.Add(
                            new ReviewIssue(
                                ReviewSeverity.Info,
                                ReviewCategory.TestCoverage,
                                $"Package '{package.Name}' has {package.LineRate:P1} line coverage. Consider adding more tests.",
                                Evidence: coverageEvidence(reportPath)));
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
                                    $"Class '{cls.Name}' in '{cls.Filename}' has no test coverage.",
                                    Evidence: coverageEvidence(reportPath)));
                        }
                    }

                    // Only analyze the first matching report
                    return;
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            incompleteReasons.Add("Coverage analysis failed.");
        }
    }

    private static ReviewEvidence coverageEvidence(string reportPath) => new() { CoverageReportPath = reportPath, SourceCount = 1 };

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

    private static void analyzeRegressionRisk(List<ReviewIssue> issues, CodingSession session)
    {
        var changedFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isSourceFile(p) && !isTestFile(p))
            .ToList();

        if (changedFiles.Count == 0)
        {
            return;
        }

        // Check for modifications to abstractions (high regression risk)
        var changedAbstractions = changedFiles
            .Where(p => p.Contains("/Abstractions/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (changedAbstractions.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.PotentialRegression,
                    $"{changedAbstractions.Count} interface(s) or abstraction(s) were modified. Verify all implementations are updated consistently."));
        }

        // Check for modifications to factories
        var changedFactories = changedFiles
            .Where(p => p.Contains("/Factories/", StringComparison.OrdinalIgnoreCase) || (Path.GetFileNameWithoutExtension(p)?.Contains("Factory", StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();

        if (changedFactories.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.PotentialRegression,
                    $"{changedFactories.Count} factory class(es) were modified. Verify all instantiation sites still work correctly."));
        }

        // Check for modifications to policies
        var changedPolicies = changedFiles
            .Where(p => p.Contains("/Policies/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (changedPolicies.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.PotentialRegression,
                    $"{changedPolicies.Count} policy class(es) were modified. Verify dependent code respects the new policy rules."));
        }
    }

    private static void analyzeAPIContracts(List<ReviewIssue> issues, CodingSession session)
    {
        var changedFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isSourceFile(p) && !isTestFile(p))
            .ToList();

        if (changedFiles.Count == 0)
        {
            return;
        }

        // Check for files with public in their purpose (likely containing public contracts)
        var publicContractFiles = changedFiles
            .Where(p => p.Contains("/Abstractions/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (publicContractFiles.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.PotentialRegression,
                    $"{publicContractFiles.Count} public contract file(s) changed. Breaking changes could affect external consumers."));
        }

        // Check if core model files were changed (potential API impact)
        var modelFiles = changedFiles
            .Where(p => p.Contains("/Models/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (modelFiles.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.PotentialRegression,
                    $"{modelFiles.Count} model class(es) changed. Verify serialization, equality, and hash code implementations are correct."));
        }
    }

    private static void analyzeChangeComplexity(List<ReviewIssue> issues, CodingSession session)
    {
        var productionFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isSourceFile(p) && !isTestFile(p))
            .ToList();

        var testFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isTestFile(p))
            .ToList();

        // Check for unbalanced change distribution (too much production, too little test)
        if (productionFiles.Count > 5 && testFiles.Count == 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.PotentialRegression,
                    $"{productionFiles.Count} production file(s) changed but no test files were added. Consider adding focused tests for the new code."));
        }

        // Check for high change density across different layers
        if (productionFiles.Count > 15)
        {
            var uniqueLayers = productionFiles
                .Select(p => extractLayer(p))
                .Where(l => l != null)
                .Distinct()
                .Count();

            if (uniqueLayers > 2)
            {
                issues.Add(
                    new ReviewIssue(
                        ReviewSeverity.Warning,
                        ReviewCategory.CodeQuality,
                        $"High complexity: {productionFiles.Count} production files changed across {uniqueLayers} different layers. This change may be too broad in scope."));
            }
        }
    }

    private static void analyzeTestEffectiveness(List<ReviewIssue> issues, CodingSession session)
    {
        var productionFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isSourceFile(p) && !isTestFile(p))
            .ToList();

        var testFiles = session
            .ChangedPaths
            .Where(p => p.Length > 0 && isTestFile(p))
            .ToList();

        if (productionFiles.Count == 0 && testFiles.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.TestCoverage,
                    $"{testFiles.Count} test file(s) changed without any production code changes. Verify tests align with existing production code."));
            return;
        }

        if (productionFiles.Count == 0)
        {
            return;
        }

        // For each changed production file, check if there's a corresponding test file
        var productionFilesWithoutTests = productionFiles
            .Where(p => !hasCorrespondingTestFile(p, testFiles))
            .ToList();

        if (productionFilesWithoutTests.Count > 0 && productionFilesWithoutTests.Count <= 3)
        {
            var fileList = string.Join(", ", productionFilesWithoutTests.Select(p => Path.GetFileName(p)));
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.TestCoverage,
                    $"No test changes found for: {fileList}. Verify that existing tests cover these changes."));
        }
        else if (productionFilesWithoutTests.Count > 3)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Warning,
                    ReviewCategory.TestCoverage,
                    $"{productionFilesWithoutTests.Count} production file(s) changed without corresponding test file updates. Consider adding or updating tests."));
        }

        // Check for test-only changes in areas where production code exists
        var testOnlyChanges = testFiles
            .Where(t => !hasCorrespondingProductionFile(t, productionFiles))
            .ToList();

        if (testOnlyChanges.Count > 0)
        {
            issues.Add(
                new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.TestCoverage,
                    $"{testOnlyChanges.Count} test file(s) changed without corresponding production changes. Ensure tests align with production code."));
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

    private static bool hasCorrespondingTestFile(string productionFile, IReadOnlyList<string> testFiles)
    {
        var productionFileName = Path.GetFileNameWithoutExtension(productionFile);
        return testFiles.Any(t => t.Contains(productionFileName, StringComparison.OrdinalIgnoreCase));
    }

    private static bool hasCorrespondingProductionFile(string testFile, IReadOnlyList<string> productionFiles)
    {
        var testFileName = Path.GetFileNameWithoutExtension(testFile);
        if (string.IsNullOrEmpty(testFileName))
        {
            return false;
        }

        testFileName = testFileName
            .Replace("Tests", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("Test", string.Empty, StringComparison.OrdinalIgnoreCase);

        return productionFiles.Any(p => p.Contains(testFileName, StringComparison.OrdinalIgnoreCase));
    }
}
