using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Performs independent multi-pass validation of review results.
/// </summary>
public sealed class IndependentReviewValidator(
    IGitDiffAnalyzer gitDiffAnalyzer,
    ICodeQualityAnalyzer codeQualityAnalyzer,
    IConfidenceScorer confidenceScorer) : IIndependentReviewValidator
{
    /// <inheritdoc />
    public async Task<List<ReviewIssue>> ValidateAsync(
        List<ReviewIssue> initialIssues,
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(initialIssues);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        var validatedIssues = new List<ReviewIssue>();
        var issueEvidence = new Dictionary<string, ReviewEvidence>();

        // First pass: collect evidence for each issue
        await collectEvidenceAsync(initialIssues, issueEvidence, session, workspaceRoot, cancellationToken);

        // Second pass: re-analyze with different heuristics
        var secondPassIssues = await performSecondPassAsync(session, workspaceRoot, cancellationToken);

        // Cross-validate issues between passes
        foreach (var issue in initialIssues)
        {
            var key = generateIssueKey(issue);
            var evidence = issueEvidence.GetValueOrDefault(key) ?? new ReviewEvidence();

            // Check if issue was confirmed in second pass
            var confirmedInSecondPass = secondPassIssues.Any(si => issuesMatch(issue, si));
            if (confirmedInSecondPass)
            {
                evidence = evidence with
                {
                    ConfirmedInSecondPass = true,
                    SourceCount = evidence.SourceCount + 1
                };
            }

            // Calculate confidence score
            var confidence = confidenceScorer.ScoreIssue(issue, evidence);

            // Add validated issue with confidence
            validatedIssues.Add(issue with { Confidence = confidence });
        }

        // Add new issues found only in second pass with lower confidence
        foreach (var secondPassIssue in secondPassIssues)
        {
            if (!initialIssues.Any(ii => issuesMatch(ii, secondPassIssue)))
            {
                var evidence = new ReviewEvidence { SourceCount = 1 };
                var confidence = confidenceScorer.ScoreIssue(secondPassIssue, evidence);
                validatedIssues.Add(secondPassIssue with { Confidence = confidence });
            }
        }

        return validatedIssues;
    }

    private async Task collectEvidenceAsync(
        List<ReviewIssue> issues,
        Dictionary<string, ReviewEvidence> evidenceMap,
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        foreach (var issue in issues)
        {
            var key = generateIssueKey(issue);
            var evidence = new ReviewEvidence
            {
                SourceCount = 1,
                HasStaticAnalysis = issue.Category == ReviewCategory.CodeQuality,
                HasCoverageData = issue.Category == ReviewCategory.TestCoverage,
                HasDiffAnalysis = issue.Location.Contains("diff", StringComparison.OrdinalIgnoreCase),
                HasArchitecturalAnalysis = issue.Category == ReviewCategory.Architecture,
                FileLocation = extractFileLocation(issue.Location),
                LineNumber = extractLineNumber(issue.Location)
            };

            evidenceMap[key] = evidence;
        }

        // Enhance evidence with actual analysis data
        await enhanceEvidenceWithDiffAnalysisAsync(evidenceMap, workspaceRoot, cancellationToken);
        await enhanceEvidenceWithCodeQualityAsync(evidenceMap, session, workspaceRoot, cancellationToken);
    }

    private async Task enhanceEvidenceWithDiffAnalysisAsync(
        Dictionary<string, ReviewEvidence> evidenceMap,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        try
        {
            var diffs = await gitDiffAnalyzer.AnalyzeDiffAsync(workspaceRoot, null, cancellationToken);

            foreach (var (key, evidence) in evidenceMap)
            {
                if (evidence.FileLocation != null)
                {
                    var matchingDiff = diffs.FirstOrDefault(d =>
                        d.Path.EndsWith(evidence.FileLocation, StringComparison.OrdinalIgnoreCase));

                    if (matchingDiff != null)
                    {
                        evidenceMap[key] = evidence with
                        {
                            HasDiffAnalysis = true,
                            SourceCount = evidence.SourceCount + 1
                        };
                    }
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Diff analysis failure does not block validation
        }
    }

    private async Task enhanceEvidenceWithCodeQualityAsync(
        Dictionary<string, ReviewEvidence> evidenceMap,
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        var sourceFiles = session.ChangedPaths
            .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (sourceFiles.Count == 0)
        {
            return;
        }

        try
        {
            var qualityIssues = await codeQualityAnalyzer.AnalyzeAsync(
                workspaceRoot,
                sourceFiles,
                cancellationToken);

            foreach (var (key, evidence) in evidenceMap)
            {
                if (evidence.FileLocation != null)
                {
                    var matchingQualityIssue = qualityIssues.FirstOrDefault(qi =>
                        qi.FilePath.EndsWith(evidence.FileLocation, StringComparison.OrdinalIgnoreCase)
                        && (!evidence.LineNumber.HasValue || qi.LineNumber == evidence.LineNumber.Value));

                    if (matchingQualityIssue != null)
                    {
                        evidenceMap[key] = evidence with
                        {
                            HasStaticAnalysis = true,
                            SourceCount = evidence.SourceCount + 1
                        };
                    }
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Quality analysis failure does not block validation
        }
    }

    private async Task<List<ReviewIssue>> performSecondPassAsync(
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        var secondPassIssues = new List<ReviewIssue>();

        // Use alternative heuristics in second pass
        await analyzeWithAlternativeHeuristicsAsync(secondPassIssues, session, workspaceRoot, cancellationToken);

        return secondPassIssues;
    }

    private async Task analyzeWithAlternativeHeuristicsAsync(
        List<ReviewIssue> issues,
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        // Alternative heuristic 1: Check for missing test files using different pattern
        var productionFiles = session.ChangedPaths
            .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                        && !p.Contains("Test", StringComparison.OrdinalIgnoreCase)
                        && !p.Contains("Mock", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var testFiles = session.ChangedPaths
            .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                        && (p.Contains("Test", StringComparison.OrdinalIgnoreCase)
                            || p.Contains("Mock", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (productionFiles.Count > 0 && testFiles.Count == 0)
        {
            issues.Add(new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.TestCoverage,
                "Production files modified without corresponding test changes (second pass confirmation).",
                string.Empty,
                ConfidenceLevel.Medium));
        }

        // Alternative heuristic 2: Analyze file size changes
        try
        {
            var diffs = await gitDiffAnalyzer.AnalyzeDiffAsync(workspaceRoot, null, cancellationToken);

            foreach (var diff in diffs.Where(d => d.AddedLines > 100))
            {
                issues.Add(new ReviewIssue(
                    ReviewSeverity.Info,
                    ReviewCategory.CodeQuality,
                    $"Large file addition detected: {diff.AddedLines} lines in {Path.GetFileName(diff.Path)}",
                    diff.Path,
                    ConfidenceLevel.High));
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Diff analysis failure does not block second pass
        }

        // Alternative heuristic 3: Check test count adequacy
        if (session.Tests == VerificationState.Passed && session.TestCount < 5)
        {
            issues.Add(new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.TestCoverage,
                $"Low test count detected: {session.TestCount} tests may not provide adequate coverage (second pass).",
                string.Empty,
                ConfidenceLevel.Medium));
        }
    }

    private static string generateIssueKey(ReviewIssue issue)
    {
        return $"{issue.Category}:{issue.Severity}:{issue.Description}:{issue.Location}";
    }

    private static bool issuesMatch(ReviewIssue issue1, ReviewIssue issue2)
    {
        return issue1.Category == issue2.Category
               && issue1.Severity == issue2.Severity
               && similarDescriptions(issue1.Description, issue2.Description);
    }

    private static bool similarDescriptions(string desc1, string desc2)
    {
        // Normalize and compare key parts
        var normalized1 = normalizeDescription(desc1);
        var normalized2 = normalizeDescription(desc2);

        return normalized1.Equals(normalized2, StringComparison.OrdinalIgnoreCase)
               || normalized1.Contains(normalized2, StringComparison.OrdinalIgnoreCase)
               || normalized2.Contains(normalized1, StringComparison.OrdinalIgnoreCase);
    }

    private static string normalizeDescription(string description)
    {
        // Remove numbers and specific file names to match similar issues
        return description
            .Replace("production", "prod", StringComparison.OrdinalIgnoreCase)
            .Replace("test", "tst", StringComparison.OrdinalIgnoreCase);
    }

    private static string? extractFileLocation(string location)
    {
        if (string.IsNullOrEmpty(location))
        {
            return null;
        }

        var colonIndex = location.IndexOf(':');
        return colonIndex > 0 ? location[..colonIndex] : location;
    }

    private static int? extractLineNumber(string location)
    {
        if (string.IsNullOrEmpty(location))
        {
            return null;
        }

        var colonIndex = location.IndexOf(':');
        if (colonIndex > 0 && colonIndex < location.Length - 1)
        {
            var lineNumberPart = location[(colonIndex + 1)..];
            var spaceIndex = lineNumberPart.IndexOf(' ');
            if (spaceIndex > 0)
            {
                lineNumberPart = lineNumberPart[..spaceIndex];
            }

            if (int.TryParse(lineNumberPart, out var lineNumber))
            {
                return lineNumber;
            }
        }

        return null;
    }
}
