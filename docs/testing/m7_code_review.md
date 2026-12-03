# M7 — Code Review Testing Guide

## Test Overview

M7 includes comprehensive tests for code review functionality:

- **CodeReviewerTests**: covering review logic
- **ReviewCodeToolTests**: covering tool integration
- **CodingSessionTests**: additional test cases for review storage
- **VerifiedChangesCompletionCriteriaTests**: additional test cases for review validation


## Running Tests

### Run All Tests

```bash
dotnet test
```

### Run M7-Specific Tests

```bash
# Review logic tests
dotnet test --filter "FullyQualifiedName~CodeReviewerTests"

# Tool integration tests
dotnet test --filter "FullyQualifiedName~ReviewCodeToolTests"

# Session tests
dotnet test --filter "FullyQualifiedName~CodingSessionTests"

# Completion criteria tests
dotnet test --filter "FullyQualifiedName~VerifiedChangesCompletionCriteriaTests"
```

### Run with Coverage

```bash
dotnet test MTPR.Agent.slnx --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

## Test Structure

### CodeReviewerTests

Tests the core review logic:

1. **ReviewAsync_WhenNoChanges_ReturnsWarning**: Validates detection of empty change sets
2. **ReviewAsync_WhenProductionChangedWithoutTests_ReturnsWarning**: Validates detection of untested production changes
3. **ReviewAsync_WhenNoTestsExecuted_ReturnsError**: Validates detection of zero test execution
4. **ReviewAsync_WhenTooManyProductionFilesChanged_ReturnsWarning**: Validates detection of excessive file changes (>10)
5. **ReviewAsync_WhenMultipleLayersChanged_ReturnsInfo**: Validates detection of multi-layer changes (>3)
6. **ReviewAsync_WhenAllGood_ReturnsNoIssues**: Validates a review with no heuristic findings
7. **ReviewAsync_NullSession_ThrowsArgumentNullException**: Validates null session input handling
8. **ReviewAsync_NullWorkspaceRoot_ThrowsArgumentException**: Validates null workspace input handling
9. **ReviewAsync_ReportsUnknownChangesAndDirtyRepository**: Validates detection of unknown locations and uncommitted changes
10. **ReviewAsync_ReportsMultipleChangedAbstractions**: Validates detection of multiple abstraction changes
11. **ReviewAsync_ContinuesWhenGitAnalysisFails**: Validates resilience to git analysis failures
12. **ReviewAsync_AcceptsTestOnlyChangesInOtherSupportedLanguages**: Validates F# and VB test file recognition
13. **ReviewAsync_WhenTestsFailed_SkipsTestCoverageAnalysis**: Validates that test coverage analysis is skipped when tests fail
14. **ReviewAsync_WhenNotGitRepository_SkipsGitChecks**: Validates that git checks are skipped for non-repository directories
15. **ReviewAsync_GeneratesCorrectSummaryWithMixedSeverities**: Validates correct summary generation with mixed severity levels

**Test Doubles:**
- `StubGitAnalyzer`: Provides controlled git status responses
- Uses partial class pattern in `CodeReviewerTests.TestDoubles.cs`

### ReviewCodeToolTests

Tests tool execution and formatting:

1. **ExecuteAsync_RecordsReviewInSession**: Validates review execution and storage
2. **ExecuteAsync_ReturnsFormattedReport**: Validates report formatting
3. **ExecuteAsync_WhenIssuesFound_FormatsThemBySeverity**: Validates severity, category and location display
4. **Definition_HasCorrectName** and **Definition_HasDescription**: Validate tool metadata

**Test Doubles:**
- `FakeReviewer`: Returns predetermined review reports
- Uses partial class pattern in `ReviewCodeToolTests.TestDoubles.cs`

### CodingSessionTests (Extensions)

Tests review storage in session:

1. **SetReview_Should_StoreReviewReport**: Validates review storage
2. **SetReview_Should_Throw_When_ReportIsNull**: Validates null input
3. **Review_Should_BeNull_Initially**: Validates initial state

### VerifiedChangesCompletionCriteriaTests (Extensions)

Tests review integration with completion criteria:

1. **GetUnmetAsync_Should_ReturnUnmet_When_ReviewNotPerformed**: Validates review requirement
2. **GetUnmetAsync_Should_ReturnEmpty_When_ReviewPassedWithNoErrors**: Validates successful review
3. **GetUnmetAsync_Should_ReturnEmpty_When_ReviewHasOnlyWarnings**: Validates warning tolerance
4. **GetUnmetAsync_Should_ReturnUnmet_When_ReviewHasErrors**: Validates error blocking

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
Passed!  - Failed:     0, Passed:   114, Skipped:     0, Total:   114
```

This includes 114 M7-specific test methods covering all review analyzers and tool integration.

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
