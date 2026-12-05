# M7 — Code Review Testing Guide

## Test Overview

M7 includes comprehensive tests across three phases:

- **Phase 1 & 2 Tests**: CodeReviewerTests (35 tests), ReviewCodeToolTests, analyzer tests, session/criteria tests
- **Phase 2b Tests**: ConfidenceScorerTests (8 tests), IndependentReviewValidatorTests (13 tests), CodeReviewerIndependentValidationTests (4 integration tests)
- **End-to-End Tests**: IndependentReviewEndToEndTests (3 tests) validating complete review workflow with real infrastructure
- **Total Coverage**: 672 total test methods (571 Core + 101 Provider tests)
- **Coverage Metrics**: 100% line, 100% branch, 100% method coverage


## Running Tests

### Run All Tests

```bash
dotnet test
```

### Run Phase 2b Tests

```bash
# Confidence scorer tests
dotnet test --filter "FullyQualifiedName~ConfidenceScorerTests"

# Independent validator tests
dotnet test --filter "FullyQualifiedName~IndependentReviewValidatorTests"

# Independent validation integration tests
dotnet test --filter "FullyQualifiedName~CodeReviewerIndependentValidationTests"
```

### Run with Coverage

```bash
dotnet test MTPR.Agent.slnx --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

## Test Structure

### Phase 1 & 2 Tests

#### CodeReviewerTests (35 tests)

Tests the core review logic (Phase 1 & 2):

1. ReviewAsync_WhenNoChanges_ReturnsWarning
2. ReviewAsync_WhenProductionChangedWithoutTests_ReturnsWarning
3. ReviewAsync_WhenNoTestsExecuted_ReturnsError
4. ReviewAsync_WhenTooManyProductionFilesChanged_ReturnsWarning
5. ReviewAsync_WhenMultipleLayersChanged_ReturnsInfo
6. ReviewAsync_WhenAllGood_ReturnsNoIssues
7. ReviewAsync_NullSession_ThrowsArgumentNullException
8. ReviewAsync_NullWorkspaceRoot_ThrowsArgumentException
9. ReviewAsync_ReportsUnknownChangesAndDirtyRepository
10. ReviewAsync_ReportsMultipleChangedAbstractions
11. ReviewAsync_ContinuesWhenGitAnalysisFails
12. ReviewAsync_AcceptsTestOnlyChangesInOtherSupportedLanguages
13. ReviewAsync_WhenTestsFailed_SkipsTestCoverageAnalysis
14. ReviewAsync_WhenNotGitRepository_SkipsGitChecks
15. ReviewAsync_GeneratesCorrectSummaryWithMixedSeverities

Plus 20 additional edge cases and integration scenarios.

**Test Doubles:**
- `StubGitAnalyzer`: Provides controlled git status responses
- Uses partial class pattern in `CodeReviewerTests.TestDoubles.cs`

#### ReviewCodeToolTests

Tests tool execution and formatting:

1. ExecuteAsync_RecordsReviewInSession
2. ExecuteAsync_ReturnsFormattedReport
3. ExecuteAsync_WhenIssuesFound_FormatsThemBySeverity
4. Definition_HasCorrectName and Definition_HasDescription

**Test Doubles:**
- `FakeReviewer`: Returns predetermined review reports
- Uses partial class pattern in `ReviewCodeToolTests.TestDoubles.cs`

#### CodingSessionTests (Extensions)

Tests review storage in session:

1. SetReview_Should_StoreReviewReport
2. SetReview_Should_Throw_When_ReportIsNull
3. Review_Should_BeNull_Initially

#### VerifiedChangesCompletionCriteriaTests (Extensions)

Tests review integration with completion criteria:

1. GetUnmetAsync_Should_ReturnUnmet_When_ReviewNotPerformed
2. GetUnmetAsync_Should_ReturnEmpty_When_ReviewPassedWithNoErrors
3. GetUnmetAsync_Should_ReturnEmpty_When_ReviewHasOnlyWarnings
4. GetUnmetAsync_Should_ReturnUnmet_When_ReviewHasErrors

#### Analyzer Tests

- CodeQualityAnalyzerTests
- CoverageAnalyzerTests
- GitDiffAnalyzerTests (with TestDoubles)

### End-to-End Tests

#### IndependentReviewEndToEndTests (2 tests)

Tests complete review workflow using real infrastructure:

**1. ReviewAsync_WithRealInfrastructure_ProducesCompleteReport**

End-to-end validation with real Git repository, build, test runner, and coverage collector:
- Creates temporary Git repository with real .NET project
- Executes actual dotnet build and test commands
- Generates real Cobertura coverage reports
- Simulates LLM response for deterministic testing
- Verifies complete review workflow from change to report

**2. MissingCoverage_WhenFileChangedOutsideTools_DetectsGap**

Validates that files changed outside of agent tools are detected and reviewed:
- File A modified through `WriteFileTool` (tracked in `session.ChangedPaths`)
- File B modified directly via `File.WriteAllTextAsync` (not tracked in session)
- Both files modified in Git working directory
- Verifies both files appear in review prompt sent to LLM
- **Result**: Confirms no coverage gap exists; Git diff captures all changes

**Key Findings:**
- `ReviewChangeInputCollector` uses Git diff as authoritative source
- All Git-modified files included in review regardless of change method
- Files changed outside tools are properly detected and reviewed
- No coverage gap for untracked tool changes

**Test Infrastructure:**
- Real Git repository in temporary directory
- Actual dotnet build/test execution
- Real coverage report generation
- Simulated LLM for deterministic assertions
- Verifies file content appears in model request

### Phase 2b Tests

#### ConfidenceScorerTests (8 tests)

Tests confidence scoring from multi-source evidence:

1. ScoreAsync_WithAllEvidence_ReturnsMaxScore
2. ScoreAsync_WithStaticAndCoverageEvidence_ReturnsHighScore
3. ScoreAsync_WithMinimalEvidence_ReturnsLowScore
4. ScoreAsync_WithNoEvidence_ReturnsVeryLowScore
5. ScoreAsync_NormalizesMultipleSourcesCorrectly
6. ScoreAsync_HandlesEdgeCases
7. ScoreAsync_ProducesConsistentResults
8. ScoreAsync_DocumentsEvidenceChain

#### IndependentReviewValidatorTests (13 tests)

Tests second-pass validation heuristics:

1. ValidateAsync_DetectsLargeAdditions
2. ValidateAsync_ChecksTestFilePattern
3. ValidateAsync_CalculatesTestCoverage
4. ValidateAsync_NormalizesIssueDescriptions
5. ValidateAsync_MapsToConfidenceLevel
6. ValidateAsync_HandlesMissingAnalyzers
7. ValidateAsync_ResolvesConflictingIssues
8. ValidateAsync_AppliesHeuristicsConsistently
9. ValidateAsync_DocumentsValidationReasoning
10. ValidateAsync_EdgeCase_EmptyChanges
11. ValidateAsync_EdgeCase_AllTestChanges
12. ValidateAsync_EdgeCase_MultipleLanguages
13. ValidateAsync_EdgeCase_LargeRepositories

#### CodeReviewerIndependentValidationTests (4 integration tests)

Tests end-to-end independent review integration:

1. ReviewAsync_WithIndependentValidator_AppliesConfidenceScores
2. ReviewAsync_WithValidatorDisabled_UsesOriginalReview
3. ReviewAsync_ValidatorCatchesRegressions
4. ReviewAsync_ValidatorImprovesReviewQuality

## Coverage Requirements

Target: 100% line and branch coverage for each production assembly in its corresponding test report, using the repository coverage settings. Coverage measures executed paths, not the substantive quality of the review.

### Key Coverage Areas

1. **All severity levels**: Info, Warning, Error
2. **All review categories**: CodeQuality, TestCoverage, PotentialRegression, Architecture
3. **Edge cases**: Null inputs, empty collections, boundary values
4. **Integration points**: Session storage, tool execution, completion criteria

## Expected Test Results

All tests should pass with zero failures:

```
Total Tests: 672
Passed: 672
Failed: 0
Skipped: 0

Line Coverage: 100% (2820/2820 lines)
Branch Coverage: 100% (1283/1283 branches)
Method Coverage: 100% (326/326 methods)
```

This includes all Phase 1, Phase 2, Phase 2b, and end-to-end tests for code review functionality.

## Troubleshooting

### Tests Fail to Compile

**Issue**: Cannot find test classes or methods.

**Solution**: Rebuild test project:
```bash
dotnet build tests/MTPR.Agent.Core.Tests/MTPR.Agent.Core.Tests.csproj
```

### Tests Fail at Runtime

**Issue**: Null reference exceptions or assertion failures.

**Solution**: Check test doubles are properly configured:
1. Verify stub methods return expected values
2. Check session state before assertions
3. Validate test data setup

### Coverage Reports Missing New Code

**Issue**: New code not appearing in coverage report.

**Solution**: Ensure tests actually execute the new code paths:
```bash
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
# Check coverage report for MTPR.Agent.Core/Reviewers and MTPR.Agent.Core/Tools
```

## Integration Testing

While M7 focuses on unit tests, integration testing can verify:

1. Full agent run with review before completion
2. Review blocking completion when errors exist
3. Review allowing completion with warnings

Example integration test scenario:

1. Start agent with coding task
2. Agent makes changes
3. Agent runs review_code
4. Review finds warnings
5. Agent runs complete_task successfully

## Performance Expectations

Review tests should execute quickly:

- Individual test: <100ms
- Full CodeReviewerTests suite: <1 second
- Full M7 test suite: <2 seconds

Slower tests may indicate I/O operations that should be mocked.

## Next Steps

After all tests pass, review:

1. [Build documentation](../building/m7_code_review.md)
2. [Coding documentation](../coding/m7_code_review.md)
3. [Project roadmap](../planning/project_roadmap.md) for the remaining M7 work
