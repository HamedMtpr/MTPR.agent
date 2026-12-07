# M7 — Code Review Testing Guide

## Test Overview

M7 includes comprehensive tests across three phases:

- **Phase 1 & 2 Tests**: CodeReviewerTests (42 tests), ReviewCodeToolTests, analyzer tests, session/criteria tests
- **Phase 2b Tests**: ConfidenceScorerTests (8 tests), IndependentReviewValidatorTests (23 tests), CodeReviewerIndependentValidationTests (4 integration tests)
- **Coverage Evidence Tests**: CurrentCoverageEvidenceTests (9 tests) validating Git path parsing and coverage validation, CurrentCoverageExecutionTests (10 tests) validating executed lines and linked workspaces, and ExecutableCodeTests (49 tests) with CurrentCoverageDeclarationTests (7 tests) validating which files need no coverage entry
- **End-to-End Tests**: IndependentReviewEndToEndTests (4 tests) validating the complete review workflow, both coverage gates and files without executable code with real infrastructure
- **Total Tests**: 742 (651 Core + 91 Provider tests)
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

### Run End-to-End Tests

```bash
# Real git, dotnet build, dotnet test and coverage collection; each test takes tens of seconds
dotnet test --filter "FullyQualifiedName~IndependentReviewEndToEndTests"
```

### Run with Coverage

```bash
dotnet test MTPR.Agent.slnx --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

## Test Structure

### Phase 1 & 2 Tests

#### CodeReviewerTests (42 tests)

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

Plus 27 additional edge cases and integration scenarios.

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

#### IndependentReviewEndToEndTests (4 tests)

Tests complete review workflow using real infrastructure:

**RealChangesAndCoverage_GateIndependentReviewAndCompletion**

End-to-end validation with real Git repository, build, test runner, and coverage collector:
- Creates temporary Git repository with real .NET project
- Commits Calculator.cs change with intentional bug, then fixes it
- Executes actual dotnet build and test commands with coverage
- Generates real Cobertura coverage reports
- Verifies that missing TestCoverage (null) blocks completion
- Tests multiple review scenarios: incomplete review, issues detected, stale changes
- Simulates LLM response for deterministic testing

**RealChangeMissingFromCoverage_BlocksIndependentReviewAndCompletion**

End-to-end proof that a changed production file missing from the current-run coverage report blocks completion. It is the same scenario as the unit test `Format_ThrowsWhen_ChangedFileNotInCoverage`, run through the real tools:
- Creates temporary Git repository with a real .NET project (`src/Calculator.cs`) and a passing test project, and commits it as the baseline
- Adds the production project `extras/` (`Multiplier.cs`) outside the agent tools and stages it, so `session.ChangedPaths` stays empty and only Git reveals the change
- The tested target `tests/App.Tests.csproj` does not reference `extras/`, so the real Cobertura report of the test run has no entry for `Multiplier.cs`
- Executes actual dotnet build and test commands with coverage; both pass
- Verifies that `review_code` reports "Current-run coverage is unavailable: Coverage is missing for one or more changed production files."
- Verifies that `complete_task` fails and that the incomplete review is its only unmet criterion
- Verifies that LLM is not called for substantive review while coverage is missing
- Then covers the same file with a real test (project reference plus `MultiplierTests.cs`), reruns build and tests, and verifies that the review completes, the reviewer receives the coverage of `Multiplier.cs`, and `complete_task` succeeds

**RealChangeNotExecutedByTests_BlocksIndependentReviewAndCompletion**

End-to-end proof that a changed production file that no test executes blocks completion:
- Uses the same baseline repository and tools as the previous test
- Adds `src/Subtractor.cs` outside the agent tools and stages it; it is compiled into the tested assembly, so the real Cobertura report lists it with zero hits
- Executes actual dotnet build and test commands with coverage; both pass
- Verifies that `review_code` reports "Current-run coverage is unavailable: The tests did not execute any line of the changed production files: src/Subtractor.cs. Add tests that execute them."
- Verifies that `complete_task` fails, that the incomplete review is its only unmet criterion, and that LLM is not called
- Then adds a real test that executes the file (`SubtractorTests.cs`), reruns build and tests, and verifies that the review completes, the reviewer receives the coverage of `Subtractor.cs`, and `complete_task` succeeds

The two tests cover both ways in which a change can lack coverage. "Missing" means that the report has no class entry for a file that declares executable code. "Not executed" means that the report lists coverable lines of the file but the test run executed none of them. A changed file with at least one executed line passes both checks; its line data is passed to the independent reviewer as evidence.

**RealChangeWithoutExecutableCode_PassesIndependentReviewAndCompletion**

End-to-end proof that C# files without executable code need no coverage entry:
- Uses the same baseline repository and tools as the previous tests
- Adds eighteen files outside the agent tools and stages them: interfaces, an enum, a delegate, empty and abstract types, constants, fields without initializers, a field-like event, extern and partial declarations, empty records, global usings and assembly attributes
- Executes actual dotnet build and test commands with coverage; both pass
- Verifies for every file that `ExecutableCode.IsDeclaredIn` returns false and that the real Cobertura report does not list it
- Verifies that the review completes, that `complete_task` succeeds, and that the reviewer receives the files in `changedFilesWithoutExecutableCode`

A coverage report cannot list such a file and no test can change that, so requiring an entry would block completion permanently. The test ties the syntax rule to the behavior of the real coverage collector on every CI platform.

**Test Infrastructure:**
- Real Git repository in temporary directory
- Actual dotnet build/test execution
- Real coverage report generation
- Simulated LLM for deterministic assertions; the source-membership evaluator is simulated in the first test and not needed in the other three
- Verifies file content appears in model request

### CurrentCoverageEvidence Tests

#### CurrentCoverageEvidenceTests

Tests coverage evidence extraction and validation:

**Git Path Parsing:**
1. `ExtractChangedFiles_DecodesTabEscape` - Paths with tab characters (\t)
2. `ExtractChangedFiles_DecodesNewlineEscape` - Paths with newline characters (\n)
3. `ExtractChangedFiles_DecodesCarriageReturnEscape` - Paths with carriage return (\r)
4. `ExtractChangedFiles_DecodesQuoteEscape` - Paths with embedded quotes
5. `ExtractChangedFiles_DecodesBackslashEscape` - Paths with backslashes
6. `ExtractChangedFiles_DecodesOctalEscape` - Paths with non-ASCII chars (octal encoded)
7. `ExtractChangedFiles_HandlesDirectUtf8Characters` - Paths with UTF-8 chars (core.quotePath=false)
8. `ExtractChangedFiles_HandlesSurrogatePairs` - Paths with emoji/non-BMP Unicode characters

**Coverage Validation:**
9. `Format_ThrowsWhen_ChangedFileNotInCoverage` - Detects missing coverage for changed files

This test validates the critical protection against coverage gaps:
- Creates a file changed only in Git diff (not in `session.ChangedPaths`)
- Provides coverage XML that excludes this file
- Verifies `Format()` throws: "Coverage is missing for one or more changed production files."
- Confirms the system detects and prevents gaps in coverage validation

The end-to-end test `RealChangeMissingFromCoverage_BlocksIndependentReviewAndCompletion` proves the same scenario with a real coverage report and shows that it blocks `complete_task`.

#### CurrentCoverageExecutionTests (10 tests)

Tests that a changed production file needs an executed line, and that coverage paths are matched for linked workspaces:

1. `Format_ThrowsWhen_NoLineOfChangedFileIsExecuted` (theory, 4 cases) - Zero, malformed, negative and missing `hits` values
2. `Format_NamesOnlyUnexecutedFilesWhen_OtherChangedFilesAreExecuted` - The message lists only the files without an executed line
3. `Format_ReturnsEvidenceWhen_AnotherClassExecutesChangedFile` - Hits are combined across the classes of a file
4. `Format_ReturnsEvidenceWhen_AnotherReportExecutesChangedFile` - Hits are combined across the reports of a test run
5. `Format_ReturnsEvidenceWhen_ChangedFileHasNoCoverableLine` - A class entry without coverable lines is not blocked
6. `Format_ReturnsEvidenceWhen_CoverageUsesPhysicalPathOfLinkedWorkspace` - A workspace reached through a symbolic link or junction, such as a temporary directory on macOS
7. `Format_ReturnsEvidenceWhen_WorkspaceDoesNotExist` - A removed workspace does not fail path resolution

#### ExecutableCodeTests (49 tests)

Tests the syntax rule that decides whether a C# file can have coverable lines:

1. `IsDeclaredIn_ReturnsFalseWhen_SourceDeclaresNoExecutableCode` (theory, 21 cases) - Empty files, global usings, assembly attributes, enums, delegates, interfaces, empty types, constants, fields without initializers, field-like events, and abstract, extern and partial members without a body
2. `IsDeclaredIn_ReturnsTrueWhen_SourceMayDeclareExecutableCode` (theory, 28 cases) - Bodies of methods, constructors, operators and accessors, auto-implemented properties, initializers, primary constructors, positional records, top-level statements, invalid syntax and `#if` directives

#### CurrentCoverageDeclarationTests (7 tests)

Tests which uncovered changed files need a coverage entry:

1. `Format_ReturnsEvidenceWhen_UncoveredChangedFilesDeclareNoExecutableCode` - Files without executable code pass and are named in `changedFilesWithoutExecutableCode`
2. `Format_ListsNoFileWithoutExecutableCodeWhen_EveryChangedFileIsCovered` - The list is empty when every changed file is covered
3. `Format_ThrowsWhen_UncoveredChangedFileMayDeclareExecutableCode` (theory, 5 cases) - Executable code, invalid syntax, conditional compilation, F# and Visual Basic files stay blocked, even next to a file that needs no coverage

### Phase 2b Tests

#### ConfidenceScorerTests (8 tests)

Tests confidence scoring from multi-source evidence:

1. ScoreIssue_WithNoEvidence_ReturnsLowConfidence
2. ScoreIssue_WithStaticAnalysis_ReturnsMediumConfidence
3. ScoreIssue_WithMultipleSources_ReturnsHighConfidence
4. ScoreIssue_WithVerification_ReturnsVerifiedConfidence
5. ScoreIssue_WithLocationButNoLineNumber_IncreasesScore
6. ScoreIssue_NullIssue_ThrowsArgumentNullException
7. ScoreIssue_NullEvidence_ThrowsArgumentNullException
8. ScoreIssue_WithLocationAndLineNumber_GivesHigherScoreThanLocationOnly

#### IndependentReviewValidatorTests (23 tests)

Tests second-pass validation heuristics (22 test methods; the theory runs two cases):

1. ValidateAsync_WithNoIssues_ReturnsEmptyList
2. ValidateAsync_WithSingleIssue_AddsConfidenceScore
3. ValidateAsync_WithRepeatedHeuristic_DoesNotIncreaseConfidence
4. ValidateAsync_WhenDescriptionsContainOneAnother_DoesNotConfirmIssue (theory, 2 cases)
5. ValidateAsync_WhenIssueIsAddedDuringAnalysis_UsesEmptyEvidence
6. ValidateAsync_NullIssues_ThrowsArgumentNullException
7. ValidateAsync_NullSession_ThrowsArgumentNullException
8. ValidateAsync_EmptyWorkspaceRoot_ThrowsArgumentException
9. ValidateAsync_WithDiffFileMatch_DoesNotClaimCorroboration
10. ValidateAsync_WithCodeQualityMatch_EnhancesEvidence
11. ValidateAsync_SameLocationDifferentFinding_IsNotEvidence
12. ValidateAsync_SecondPassFindsNewIssue_AddsToResults
13. ValidateAsync_WithNonCsFiles_SkipsCodeQualityAnalysis
14. ValidateAsync_WithCodeQualityAnalyzerFailure_ReportsFailure
15. ValidateAsync_WithLargeFileAdditions_DetectsInSecondPass
16. ValidateAsync_WithGitDiffAnalyzerFailure_ReportsFailure
17. ValidateAsync_WithCancellation_ThrowsOperationCanceledException
18. ValidateAsync_WithIssuesHavingSimilarDescriptions_MatchesCorrectly
19. ValidateAsync_WithLocationContainingLineAndSpace_ExtractsLineNumber
20. ValidateAsync_WithLocationWithoutColon_ExtractsFileOnly
21. ValidateAsync_WithLocationWithInvalidLineNumber_HandlesGracefully
22. ValidateAsync_WithEmptyLocation_HandlesGracefully

#### CodeReviewerIndependentValidationTests (4 integration tests)

Tests independent validation integrated into `CodeReviewer`:

1. ReviewAsync_WithIndependentValidator_AddsConfidenceScores
2. ReviewAsync_WithoutIndependentValidator_UsesDefaultConfidence
3. ReviewAsync_WithSecondPass_DoesNotClaimIndependentConfirmation
4. ReviewAsync_WithIndependentValidator_DetectsLowConfidenceIssues

## Coverage Requirements

Target: 100% line and branch coverage for each production assembly in its corresponding test report, using the repository coverage settings. Coverage measures executed paths, not the substantive quality of the review.

The `CI` workflow runs the full suite on Ubuntu, Windows and macOS for pushes to `main`, `M*` and `temp/**` branches. The `Test Coverage` workflow enforces the 100% gate on Ubuntu for the M7 working branch.

### Key Coverage Areas

1. **All severity levels**: Info, Warning, Error
2. **All review categories**: CodeQuality, TestCoverage, PotentialRegression, Architecture
3. **Edge cases**: Null inputs, empty collections, boundary values
4. **Integration points**: Session storage, tool execution, completion criteria

## Expected Test Results

All tests should pass with zero failures:

```
Total Tests: 742
Passed: 742
Failed: 0
Skipped: 0

Line Coverage: 100% (2917/2917 lines)
Branch Coverage: 100% (1375/1375 branches)
Method Coverage: 100% (334/334 methods)
```

This includes all Phase 1, Phase 2, Phase 2b, coverage evidence, and end-to-end tests for code review functionality.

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

The four `RealDotnet` end-to-end tests are the exception: they run real `git`, `dotnet build` and `dotnet test` processes and each takes tens of seconds.

## Next Steps

After all tests pass, review:

1. [Build documentation](../building/m7_code_review.md)
2. [Coding documentation](../coding/m7_code_review.md)
3. [Project roadmap](../planning/project_roadmap.md) for the remaining M7 work
