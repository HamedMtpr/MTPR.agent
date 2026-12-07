using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Applies secondary heuristics and evidence scoring without establishing independent review.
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

            // Calculate confidence score
            var confidence = confidenceScorer.ScoreIssue(issue, evidence);

            // Add validated issue with confidence
            validatedIssues.Add(issue with { Confidence = confidence, Evidence = evidence });
        }

        // Add new issues found only in second pass with lower confidence
        foreach (var secondPassIssue in secondPassIssues)
        {
            if (!initialIssues.Any(ii => issuesMatch(ii, secondPassIssue)))
            {
                var evidence = new ReviewEvidence();
                var confidence = confidenceScorer.ScoreIssue(secondPassIssue, evidence);
                validatedIssues.Add(secondPassIssue with { Confidence = confidence, Evidence = evidence });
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
            var evidence = (issue.Evidence ?? new ReviewEvidence()) with
            {
                FileLocation = extractFileLocation(issue.Location),
                LineNumber = extractLineNumber(issue.Location)
            };

            evidenceMap[key] = evidence;
        }

        await enhanceEvidenceWithCodeQualityAsync(issues, evidenceMap, session, workspaceRoot, cancellationToken);
    }

    private async Task enhanceEvidenceWithCodeQualityAsync(
        List<ReviewIssue> issues,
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

        var qualityIssues = await codeQualityAnalyzer.AnalyzeAsync(
                workspaceRoot,
                sourceFiles,
                cancellationToken);

        foreach (var issue in issues)
        {
            var key = generateIssueKey(issue);
            var evidence = evidenceMap[key];
            if (issue.Category == ReviewCategory.CodeQuality && evidence.FileLocation != null && evidence.LineNumber.HasValue)
            {
                var matchingQualityIssue = qualityIssues.FirstOrDefault(qi =>
                    qi.FilePath.Replace('\\', '/').Equals(evidence.FileLocation.Replace('\\', '/'), StringComparison.Ordinal)
                    && qi.LineNumber == evidence.LineNumber.Value
                    && qi.Description.Equals(issue.Description, StringComparison.Ordinal));

                if (matchingQualityIssue != null)
                {
                    evidenceMap[key] = evidence with
                    {
                        HasStaticAnalysis = true,
                        SourceCount = 1
                    };
                }
            }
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
                "Production code was changed but no test files were modified.",
                string.Empty,
                ConfidenceLevel.Medium));
        }

        // Alternative heuristic 2: Analyze file size changes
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
               && issue1.Description.Equals(issue2.Description, StringComparison.Ordinal)
               && issue1.Location.Equals(issue2.Location, StringComparison.Ordinal);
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
