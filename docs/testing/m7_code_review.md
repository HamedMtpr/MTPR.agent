# M7 — Code Review Testing Guide

## Test Overview

M7 includes comprehensive tests for code review functionality:

- **CodeReviewerTests**: 7 test cases covering review logic
- **ReviewCodeToolTests**: 5 test cases covering tool integration
- **CodingSessionTests**: 3 additional test cases for review storage
- **VerifiedChangesCompletionCriteriaTests**: 4 additional test cases for review validation

Total: 19 new test cases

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
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

## Test Structure

### CodeReviewerTests

Tests the core review logic:

1. **ReviewAsync_Should_ReportWarning_When_NoChangesRecorded**: Validates detection of empty change sets
2. **ReviewAsync_Should_ReportWarning_When_ChangesAtUnknownLocations**: Validates detection of unknown file locations
3. **ReviewAsync_Should_ReportWarning_When_ProductionChangedWithoutTests**: Validates detection of untested production changes
4. **ReviewAsync_Should_ReportWarning_When_TooManyFilesChanged**: Validates detection of excessive file changes (>10)
5. **ReviewAsync_Should_ReportInfo_When_ManyLayersChanged**: Validates detection of multi-layer changes (>3)
6. **ReviewAsync_Should_ReportNoIssues_When_AllChecksPass**: Validates successful review with no issues
7. **ReviewAsync_Should_Throw_When_SessionIsNull**: Validates null input handling

**Test Doubles:**
- `StubGitAnalyzer`: Provides controlled git status responses
- `StubCodeAnalyzer`: Provides code analysis data
- Uses partial class pattern in `CodeReviewerTests.TestDoubles.cs`

### ReviewCodeToolTests

Tests tool execution and formatting:

1. **ExecuteAsync_Should_PerformReviewAndStoreInSession**: Validates review execution
2. **ExecuteAsync_Should_FormatIssuesBySeverity**: Validates report formatting with severity grouping
3. **ExecuteAsync_Should_IncludeIssueCategoryInReport**: Validates category display
4. **Definition_Should_HaveCorrectMetadata**: Validates tool schema
5. **ExecuteAsync_Should_Throw_When_SessionIsNull**: Validates null handling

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

Target: 100% line coverage for all new code

### Key Coverage Areas

1. **All severity levels**: Info, Warning, Error
2. **All review categories**: CodeQuality, TestCoverage, PotentialRegression, Architecture
3. **Edge cases**: Null inputs, empty collections, boundary values
4. **Integration points**: Session storage, tool execution, completion criteria

## Expected Test Results

All tests should pass with zero failures:

```
Passed!  - Failed:     0, Passed:    XX, Skipped:     0, Total:    XX
```

Where XX includes all existing tests plus 19 new tests.

## Test Patterns Used

### 1. Arrange-Act-Assert (AAA)

All tests follow the AAA pattern:

```csharp
[Fact]
public async Task TestName()
{
    // Arrange
    var session = new CodingSession();
    session.RecordChange("file.cs");
    
    // Act
    var result = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);
    
    // Assert
    result.Issues.Should().ContainSingle();
}
```

### 2. Test Doubles via Partial Classes

Stubs and fakes are defined in separate `.TestDoubles.cs` files using partial classes:

```csharp
// CodeReviewerTests.cs
public sealed partial class CodeReviewerTests : UnitTest { }

// CodeReviewerTests.TestDoubles.cs
public sealed partial class CodeReviewerTests
{
    private sealed class StubGitAnalyzer : IGitAnalyzer { }
}
```

### 3. Fluent Assertions

Uses FluentAssertions for readable assertions:

```csharp
result.Issues.Should().ContainSingle();
result.Summary.Should().Contain("warning");
actual.Should().Throw<ArgumentNullException>();
```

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
3. [Project roadmap](../planning/project_roadmap.md) to mark M7 complete
