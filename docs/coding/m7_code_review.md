# M7 — Code Review Implementation

## Overview

Milestone 7 adds automated code review capabilities to analyze changes made during autonomous coding sessions. The review identifies quality issues, test coverage gaps, potential regressions, and architectural violations before task completion.

## Architecture

### Core Components

#### 1. Review Models (`Models/Coding/`)

- **ReviewReport**: Contains the complete review result with issues and summary
- **ReviewIssue**: Represents a single issue found during review
- **ReviewSeverity**: Enum defining issue criticality (Info, Warning, Error)
- **ReviewCategory**: Enum classifying issue types (CodeQuality, TestCoverage, PotentialRegression, Architecture)

#### 2. ICodeReviewer Interface (`Abstractions/Coding/`)

Defines the contract for code review implementations:

```csharp
public interface ICodeReviewer
{
    Task<ReviewReport> ReviewAsync(
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken);
}
```

#### 3. CodeReviewer Implementation (`Reviewers/`)

The main implementation analyzes:

- **Change Analysis**: Validates that changes were recorded and can be verified
- **Code Quality**: Checks for suspicious patterns (too many files changed, missing tests)
- **Test Coverage**: Ensures adequate test execution
- **Architecture**: Detects cross-layer changes and interface instability

**Key Methods:**

- `analyzeChangesAsync`: Checks git status and change locations
- `analyzeCodeQuality`: Examines changed file patterns
- `analyzeTestCoverage`: Validates test execution
- `analyzeArchitecture`: Detects architectural concerns

#### 4. ReviewCodeTool (`Tools/`)

Exposes code review as an agent tool:

- Name: `review_code`
- Takes no parameters
- Records review result in CodingSession
- Returns formatted report

#### 5. Integration with Completion Criteria

`VerifiedChangesCompletionCriteria` now requires:

1. Review must be performed (session.Review is not null)
2. No errors in the review report
3. Build and tests still pass
4. Changes are covered by the build/test target

Warnings and info messages do not block completion.

## Review Categories and Severity

### Severity Levels

- **Error**: Must be fixed before completion (e.g., no tests executed)
- **Warning**: Should be addressed (e.g., production changed without tests)
- **Info**: Informational only (e.g., many layers changed)

### Categories

- **CodeQuality**: Code structure and patterns
- **TestCoverage**: Test execution and coverage
- **PotentialRegression**: Risk indicators
- **Architecture**: Layer and interface concerns

## Review Rules

### Code Quality Rules

1. No changes recorded → Warning
2. Unknown change locations → Warning per unknown change
3. More than 10 production files changed → Warning
4. Production changed without test changes → Warning

### Test Coverage Rules

1. No tests executed → Error
2. Fewer than 3 tests → Info

### Architecture Rules

1. Multiple abstractions changed with implementations → Warning
2. Changes span more than 3 layers → Info

## Usage Flow

1. Agent makes changes using write_file, run_command, etc.
2. Agent builds and tests the changes
3. Agent calls `review_code` before `complete_task`
4. ReviewCodeTool analyzes the session and records the report
5. CompleteTaskTool checks completion criteria
6. If review has errors, task cannot complete
7. Agent addresses errors and reviews again

## Extension Points

### Custom Reviewers

Implement `ICodeReviewer` to add custom review logic:

```csharp
public class CustomReviewer : ICodeReviewer
{
    public async Task<ReviewReport> ReviewAsync(
        CodingSession session,
        string workspaceRoot,
        CancellationToken cancellationToken)
    {
        var issues = new List<ReviewIssue>();
        
        // Custom analysis logic
        
        return new ReviewReport(issues, generateSummary(issues));
    }
}
```

### Composite Reviewers

Combine multiple reviewers:

```csharp
public class CompositeReviewer : ICodeReviewer
{
    private readonly IReadOnlyList<ICodeReviewer> reviewers;
    
    public async Task<ReviewReport> ReviewAsync(...)
    {
        var allIssues = new List<ReviewIssue>();
        
        foreach (var reviewer in reviewers)
        {
            var report = await reviewer.ReviewAsync(session, workspaceRoot, cancellationToken);
            allIssues.AddRange(report.Issues);
        }
        
        return new ReviewReport(allIssues, generateSummary(allIssues));
    }
}
```

## Dependencies

- **IGitAnalyzer**: Provides git status information
- **ICodeAnalyzer**: Provides code analysis capabilities (not yet heavily utilized)
- **CodingSession**: Source of changes and verification state
- **RepositoryAnalyzer**: Supplies the analyzers to CodeReviewer

## Testing Strategy

### Unit Tests

1. **CodeReviewerTests**: Tests all review rules and edge cases
2. **ReviewCodeToolTests**: Tests tool execution and formatting
3. **CodingSessionTests**: Tests SetReview method
4. **VerifiedChangesCompletionCriteriaTests**: Tests review integration

### Test Coverage

- All severity levels and categories
- Null/invalid input handling
- Edge cases (no changes, no tests, etc.)
- Integration with completion criteria

## Future Enhancements

1. **Static Analysis Integration**: Use Roslyn analyzers for deeper code quality checks
2. **Coverage Reports**: Parse test coverage reports for precise metrics
3. **Custom Rules**: Allow configuration of review rules
4. **Historical Comparison**: Compare current changes against previous reviews
5. **Security Analysis**: Add security-focused review rules
6. **Performance Analysis**: Detect potential performance issues
