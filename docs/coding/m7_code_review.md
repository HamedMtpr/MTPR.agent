# M7 — Code Review Implementation

## Overview

Milestone 7 adds automated code review capabilities with independent substantive verification. The review identifies quality issues, test coverage gaps, potential regressions, and architectural violations before task completion.

**Phase 1:** Core review logic with heuristic analysis

**Phase 2:** Independent analyzers for:
- Git diff analysis (changed code patterns)
- Code quality assessment (Roslyn-based)
- Test coverage measurement (Cobertura XML parsing)

**Phase 2b:** Independent substantive review with confidence scoring
- Multi-pass analysis with different heuristics
- Confidence scoring from multiple evidence sources
- Second-pass validation to verify review independence

## Architecture

### Phase 1: Core Review Logic

#### Review Models (`Models/Coding/`)

- **ReviewReport**: Contains the complete review result with issues and summary
- **ReviewIssue**: Represents a single issue found during review
- **ReviewSeverity**: Enum defining issue criticality (Info, Warning, Error)
- **ReviewCategory**: Enum classifying issue types (CodeQuality, TestCoverage, PotentialRegression, Architecture)

#### ICodeReviewer Interface (`Abstractions/Coding/`)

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

#### CodeReviewer Implementation (`Reviewers/`)

The main implementation analyzes changes using injected analyzers:

**Key Methods:**

- `analyzeChangesAsync`: Uses IGitDiffAnalyzer for git change patterns
- `analyzeCodeQuality`: Uses ICodeQualityAnalyzer with Roslyn analysis
- `analyzeTestCoverage`: Uses ICoverageAnalyzer for Cobertura coverage
- `analyzeArchitecture`: Detects cross-layer and abstraction changes

#### ReviewCodeTool (`Tools/`)

Exposes code review as an agent tool:

- Name: `review_code`
- Takes no parameters
- Records review result in CodingSession
- Returns formatted report

#### Integration with Completion Criteria

`VerifiedChangesCompletionCriteria` now requires:

1. Review must be performed (session.Review is not null)
2. No errors in the review report
3. Build and tests still pass
4. Changes are covered by the build/test target

Warnings and info messages do not block completion.

### Phase 2: Independent Analyzers

#### 1. GitDiffAnalyzer (`Analyzers/GitDiffAnalyzer.cs`)

Analyzes git diffs for change patterns:

**Models:**
- `FileDiff`: Represents a changed file with hunks
- `DiffHunk`: Represents a contiguous change block
- `DiffLine`: Individual added/removed/context line
- `FileChangeType`: Enum (Added, Modified, Deleted)

**Key Methods:**

```csharp
public async Task<IReadOnlyList<FileDiff>> AnalyzeDiffAsync(
    string repositoryRoot,
    CancellationToken cancellationToken)
```

**Analysis:**
- Parses unified diff format from `git diff`
- Identifies file types and change magnitudes
- Detects cross-language changes
- Extracts hunk context for precise localization

#### 2. CodeQualityAnalyzer (`Analyzers/CodeQualityAnalyzer.cs`)

Uses Roslyn to analyze C# code quality:

**Models:**
- `CodeQualityIssue`: Represents a quality finding
- `CodeQualitySeverity`: Enum (Info, Warning, Error)

**Key Methods:**

```csharp
public async Task<IReadOnlyList<CodeQualityIssue>> AnalyzeAsync(
    string projectPath,
    CancellationToken cancellationToken)
```

**Analysis:**
- Loads and parses C# projects with Roslyn
- Checks method complexity (threshold: 15 cyclomatic complexity)
- Detects nested depth (threshold: 5 levels)
- Identifies missing XML documentation
- Flags potential null reference issues
- Configurable thresholds for customization

#### 3. CoverageAnalyzer (`Analyzers/CoverageAnalyzer.cs`)

Parses Cobertura XML coverage reports:

**Models:**
- `CoverageInfo`: Overall coverage summary (line, branch, method %)
- `PackageCoverage`: Package-level metrics
- `ClassCoverage`: Class-level metrics with line ranges

**Key Methods:**

```csharp
public async Task<CoverageInfo> AnalyzeAsync(
    string coverageReportPath,
    CancellationToken cancellationToken)
```

**Analysis:**
- Loads and parses Cobertura XML format
- Extracts line, branch, and method coverage percentages
- Identifies classes and methods with low coverage (<80%)
- Associates coverage data with source files and line ranges
- Preserves package→class hierarchy for precise metrics

#### Analyzer Integration

CodeReviewer orchestrates all three analyzers:

```csharp
public CodeReviewer(
    IGitAnalyzer gitAnalyzer,
    IGitDiffAnalyzer gitDiffAnalyzer,
    ICodeQualityAnalyzer codeQualityAnalyzer,
    ICoverageAnalyzer coverageAnalyzer)
```

Each analyzer failure is caught and logged; analysis continues with available data.

## Phase 2b: Independent Substantive Review

### ConfidenceScorer

Maps evidence from multiple sources into confidence levels:

**Evidence Sources:**
- **Static Analysis** (+2): Code quality issues detected via Roslyn
- **Coverage Analysis** (+2): Test coverage data from Cobertura
- **Diff Analysis** (+1): Change patterns from git diffs
- **Architecture Analysis** (+1): Layer and abstraction violations

**Confidence Mapping:**
- Verified (≥9): Strong evidence across sources
- High (≥6): Multiple evidence sources align
- Medium (≥3): Single or partial evidence
- Low (<3): Insufficient evidence

**Usage:**
```csharp
var scorer = new ConfidenceScorer();
var confidence = scorer.ScoreConfidence(
    hasStaticAnalysisIssue: true,
    hasCoverageIssue: true,
    hasDiffConcern: false,
    hasArchitectureConcern: false);
```

### IndependentReviewValidator

Performs second-pass analysis with alternative heuristics to verify review independence:

**Second-Pass Heuristics:**
1. **Test File Pattern Detection**: Identifies test files via naming conventions and project structure
2. **Large Addition Analysis**: Flags files with significant new code (>50 lines added)
3. **Low Test Count Analysis**: Detects sessions with insufficient test execution

**Key Methods:**
```csharp
public async Task<ReviewReport> ValidateAsync(
    ReviewReport initialReport,
    CodingSession session,
    string workspaceRoot,
    CancellationToken cancellationToken)
```

**Validation Process:**
1. Analyzes issues from initial review
2. Applies alternative heuristics for each issue
3. Scores confidence for each issue
4. Returns enhanced report with confidence levels

### Integration with CodeReviewer

CodeReviewer now accepts an optional `IIndependentReviewValidator`:

```csharp
public CodeReviewer(
    IGitAnalyzer gitAnalyzer,
    IGitDiffAnalyzer gitDiffAnalyzer,
    ICodeQualityAnalyzer codeQualityAnalyzer,
    ICoverageAnalyzer coverageAnalyzer,
    IIndependentReviewValidator? independentValidator = null)
```

**Review Flow:**
1. Initial review by all analyzers (Phase 1 & 2)
2. If validator present: performs second-pass analysis
3. Applies confidence scores to issues
4. Returns report with confidence levels

**Backward Compatibility:**
- Validator is optional (null by default)
- Without validator: all issues use Medium confidence
- With validator: issues scored based on evidence

## Review Categories and Severity

### Severity Levels

- **Error**: Must be fixed before completion (e.g., no tests executed)
- **Warning**: Should be addressed (e.g., production changed without tests)
- **Info**: Informational only (e.g., many layers changed)

### Categories

- **CodeQuality**: Code structure and patterns (Roslyn-based)
- **TestCoverage**: Test execution and coverage metrics (Cobertura-based)
- **PotentialRegression**: Risk indicators from diff analysis
- **Architecture**: Layer and interface concerns

## Review Rules

### Code Quality Rules (Phase 2: Roslyn)

1. Method complexity > 15 → Warning
2. Nesting depth > 5 → Warning
3. Missing XML documentation → Info
4. Potential null reference → Warning

### Diff Analysis Rules (Phase 2: GitDiffAnalyzer)

1. Cross-language changes (C# + VB + F# mixed) → Warning
2. Large file changes (>500 lines added) → Warning
3. Multiple file changes in different layers → Info

### Test Coverage Rules (Phase 2: CoverageAnalyzer)

1. Overall coverage < 80% → Warning
2. Changed classes with coverage < 70% → Warning
3. No test coverage data available → Info

### Legacy Rules (Phase 1: Heuristic)

1. No changes recorded → Warning
2. Unknown change locations → Warning per unknown change
3. More than 10 production files changed → Warning
4. Production changed without test changes → Warning
5. No tests executed → Error
6. Fewer than 3 tests → Info
7. Multiple abstractions changed with implementations → Warning
8. Changes span more than 3 layers → Info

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
            var report = await reviewer.ReviewAsync(
                session,
                workspaceRoot,
                cancellationToken);
            allIssues.AddRange(report.Issues);
        }
        
        return new ReviewReport(allIssues, generateSummary(allIssues));
    }
}
```

## Dependencies

- **IGitAnalyzer**: Provides git status information
- **IGitDiffAnalyzer**: Parses unified diff output for change analysis
- **ICodeQualityAnalyzer**: Performs Roslyn-based code quality checks
- **ICoverageAnalyzer**: Parses Cobertura XML coverage reports
- **CodingSession**: Source of changes and verification state

## Testing Strategy

### Unit Tests

1. **CodeReviewerTests**: Tests all review rules and edge cases (Phase 1 & 2) — 42 tests
2. **ReviewCodeToolTests**: Tests tool execution and formatting
3. **GitDiffAnalyzerTests**: Tests diff parsing and change detection
4. **CodeQualityAnalyzerTests**: Tests Roslyn analysis and rule application
5. **CoverageAnalyzerTests**: Tests Cobertura XML parsing
6. **CodingSessionTests**: Tests SetReview method
7. **VerifiedChangesCompletionCriteriaTests**: Tests review integration

### Phase 2b Tests

1. **ConfidenceScorerTests**: 8 tests covering all evidence combinations
   - Multi-source evidence scoring
   - All confidence level boundaries
   - Edge cases (no evidence, all evidence)

2. **IndependentReviewValidatorTests**: 23 tests covering validation logic
   - Second-pass heuristics (test pattern, large additions, low test count)
   - Confidence score mapping
   - Issue resolution across passes
   - Edge cases (normalized descriptions, similar issue detection)

3. **CodeReviewerIndependentValidationTests**: 4 integration tests
   - Validator integration into CodeReviewer
   - Confidence score application
   - Backward compatibility (without validator)
   - Real-world scenarios

### Test Coverage

- **Line Coverage**: 100% (2917/2917 lines)
- **Branch Coverage**: 100% (1375/1375 branches)
- **Method Coverage**: 100% (334/334 methods)
- **Total Tests**: 742 (all passing)
- All severity levels and categories
- Null/invalid input handling
- Edge cases (no changes, no tests, empty diffs, etc.)
- Integration with completion criteria
- Analyzer failure resilience
- Independent validation scenarios
- End-to-end validation with real infrastructure

### End-to-End Validation

Four end-to-end tests validate the complete review workflow using real infrastructure:

**Full Workflow Validation** (`RealChangesAndCoverage_GateIndependentReviewAndCompletion`)

Tests the complete review process from start to finish:
- Creates a real Git repository in a temporary directory
- Adds a simple .NET project with production and test code (Calculator.Add with intentional bug)
- Commits baseline, then fixes Calculator.cs (a - b → a + b)
- Executes real `dotnet build` and `dotnet test` commands with coverage
- Generates actual Cobertura coverage reports
- Verifies that missing TestCoverage blocks completion (session.SetTestCoverage(null) → CompleteTaskTool fails)
- Verifies that restored coverage enables independent review and completion
- Tests multiple review scenarios: incomplete review, issues detected, stale changes
- Simulates LLM responses for deterministic testing

This test confirms that all infrastructure components work together correctly and that coverage evidence gates task completion.

**Missing Coverage Detection** (`RealChangeMissingFromCoverage_BlocksIndependentReviewAndCompletion`)

End-to-end validation of coverage gap detection, using the scenario of the unit test `Format_ThrowsWhen_ChangedFileNotInCoverage`:
- Creates a real Git repository with a .NET project (`src/Calculator.cs`) and a passing test project, committed as the baseline
- Adds the production project `extras/` (`Multiplier.cs`) outside the agent tools and stages it; `session.ChangedPaths` stays empty, so only the Git diff reveals the change
- The tested target does not reference `extras/`, so the real Cobertura report of the test run has no entry for `Multiplier.cs`
- Executes real `dotnet build` and `dotnet test` with coverage; both pass
- Confirms `Review.IncompleteReasons` contains "Current-run coverage is unavailable: Coverage is missing for one or more changed production files."
- Verifies that `CompleteTaskTool` fails and that the incomplete review is its only unmet criterion
- Confirms LLM is not invoked for substantive review while coverage is missing
- Covers the same file with a real test (project reference plus `MultiplierTests.cs`), reruns build and tests, and verifies that the review completes, the reviewer receives the coverage of `Multiplier.cs`, and `CompleteTaskTool` succeeds

This test proves that the missing coverage, and nothing else, blocks completion, and that supplying coverage for the same file removes the block.

**Unexecuted Change Detection** (`RealChangeNotExecutedByTests_BlocksIndependentReviewAndCompletion`)

End-to-end validation that a changed production file needs an executed line:
- Uses the same baseline repository and tools as the previous test
- Adds `src/Subtractor.cs` outside the agent tools and stages it; it is compiled into the tested assembly, so the real Cobertura report lists it with zero hits
- Executes real `dotnet build` and `dotnet test` with coverage; both pass
- Confirms `Review.IncompleteReasons` contains "Current-run coverage is unavailable: The tests did not execute any line of the changed production files: src/Subtractor.cs. Add tests that execute them."
- Verifies that `CompleteTaskTool` fails, that the incomplete review is its only unmet criterion, and that LLM is not invoked
- Adds a real test that executes the file, reruns build and tests, and verifies that the review completes and `CompleteTaskTool` succeeds

This test proves that a file listed in the report without any executed line blocks completion until a test executes it.

**Declaration-Only Change** (`RealChangeWithoutExecutableCode_PassesIndependentReviewAndCompletion`)

End-to-end validation that files without executable code need no coverage entry:
- Uses the same baseline repository and tools as the previous tests
- Adds eighteen C# files outside the agent tools and stages them: interfaces, an enum, a delegate, empty and abstract types, constants, fields without initializers, a field-like event, extern and partial declarations, empty records, global usings and assembly attributes
- Executes real `dotnet build` and `dotnet test` with coverage; both pass
- Confirms for every file that `ExecutableCode.IsDeclaredIn()` returns false and that the real Cobertura report does not list it
- Verifies that the review completes, `CompleteTaskTool` succeeds, and the reviewer receives the files in `changedFilesWithoutExecutableCode`

This test ties the syntax rule to the behavior of the real coverage collector on every CI platform.

**Coverage Gap Protection:**

The system protects against coverage gaps through multiple mechanisms:

1. **Git Diff Analysis**: `ReviewChangeInputCollector` uses Git diff as the authoritative source, capturing ALL modified files regardless of how they were changed

2. **Missing Coverage Detection**: `CurrentCoverageEvidence.Format()` validates that every changed production file that declares executable code has an entry in the coverage reports of the current test run:
   - Extracts changed files from staged, working tree, and committed diffs
   - Filters to production source files (`.cs`, `.fs`, `.vb` excluding test paths)
   - Cross-references with Cobertura coverage XML reports
   - Throws `InvalidOperationException` if any changed production file has no class entry in those reports, unless it is a C# file without executable code
   - `ExecutableCode.IsDeclaredIn()` decides that from syntax alone: enums, delegates, members without a body, constants, fields without an initializer and field-like events compile to no coverable line, so a report cannot list such a file and no test can change that
   - Bodies, initializers, auto-implemented properties and primary constructors count as executable code; so do invalid syntax and `#if` directives, and F# and Visual Basic files are never exempt
   - Names the exempt files to the independent reviewer in `changedFilesWithoutExecutableCode`
   - Throws `InvalidOperationException` naming the files if the reports list coverable lines for a changed production file but the current test run executed none of them
   - Combines hits across all classes and reports of the run; a class entry without coverable lines is not blocked
   - Also matches paths that the compiler recorded below the physical location of a workspace reached through a symbolic link or junction, such as a temporary directory on macOS
   - A changed file with at least one executed line passes; its line data is passed to the independent reviewer as evidence

3. **Unit Test Coverage**: `CurrentCoverageEvidenceTests.Format_ThrowsWhen_ChangedFileNotInCoverage` validates this protection:
   - Creates a file that appears only in Git diff (not in `session.ChangedPaths`)
   - Provides coverage XML that excludes this file
   - Confirms exception is thrown: "Coverage is missing for one or more changed production files."
   - `CurrentCoverageExecutionTests` validates the executed-line rule, the combination of hits across classes and reports, and linked workspaces
   - `ExecutableCodeTests` and `CurrentCoverageDeclarationTests` validate which files need no coverage entry

4. **End-to-End Validation**: `RealChangeMissingFromCoverage_BlocksIndependentReviewAndCompletion` confirms the complete workflow:
   - Stages a production file, outside the agent tools, in a project that the tested target does not reference
   - Runs real dotnet build and test with coverage collection; the real report has no entry for the file
   - Verifies that review detects the gap and that it alone blocks completion
   - Confirms LLM is not invoked while coverage is missing
   - Verifies that completion is accepted once a real test covers the same file
   - `RealChangeNotExecutedByTests_BlocksIndependentReviewAndCompletion` repeats the workflow for a file that the report lists with zero hits
   - `RealChangeWithoutExecutableCode_PassesIndependentReviewAndCompletion` confirms that the real report lists no file without executable code and that such files do not block completion

This multi-layer approach ensures comprehensive change detection and coverage validation.

## Future Enhancements

1. **Potential Regression Detection**: Heuristic analysis of changed abstractions
2. **Architecture Review**: Enhanced layer dependency validation
3. **Custom Rules Configuration**: Allow user-defined review rules
4. **Historical Comparison**: Compare current changes against previous reviews
5. **Security Analysis**: Add security-focused review rules
6. **Performance Analysis**: Detect potential performance issues
7. **Metrics Trending**: Track review metrics over time
