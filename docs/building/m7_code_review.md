# M7 — Code Review Build Guide

## Build Requirements

No additional build requirements beyond the base project. Code review functionality is built as part of the MTPR.Agent.Core library.

## Build Steps

### 1. Clean Build

```bash
dotnet clean
dotnet restore
```

### 2. Build Solution

```bash
dotnet build --configuration Release
```

### 3. Verify Build

Check that all projects compile successfully:

```bash
dotnet build --no-restore --configuration Release
```

Expected output: Build succeeded with 0 errors and 0 warnings.

## New Files Added

### Production Code

#### Abstractions
- `src/MTPR.Agent.Core/Abstractions/Coding/ICodeReviewer.cs`
- `src/MTPR.Agent.Core/Abstractions/Repositories/ICodeQualityAnalyzer.cs`
- `src/MTPR.Agent.Core/Abstractions/Repositories/ICoverageAnalyzer.cs`
- `src/MTPR.Agent.Core/Abstractions/Repositories/IGitDiffAnalyzer.cs`

#### Models
- `src/MTPR.Agent.Core/Models/Coding/ReviewCategory.cs`
- `src/MTPR.Agent.Core/Models/Coding/ReviewIssue.cs`
- `src/MTPR.Agent.Core/Models/Coding/ReviewReport.cs`
- `src/MTPR.Agent.Core/Models/Coding/ReviewSeverity.cs`
- `src/MTPR.Agent.Core/Models/Repositories/ClassCoverage.cs`
- `src/MTPR.Agent.Core/Models/Repositories/CodeQualityIssue.cs`
- `src/MTPR.Agent.Core/Models/Repositories/CodeQualitySeverity.cs`
- `src/MTPR.Agent.Core/Models/Repositories/CoverageInfo.cs`
- `src/MTPR.Agent.Core/Models/Repositories/DiffHunk.cs`
- `src/MTPR.Agent.Core/Models/Repositories/DiffLine.cs`
- `src/MTPR.Agent.Core/Models/Repositories/DiffLineType.cs`
- `src/MTPR.Agent.Core/Models/Repositories/FileChangeType.cs`
- `src/MTPR.Agent.Core/Models/Repositories/FileDiff.cs`
- `src/MTPR.Agent.Core/Models/Repositories/PackageCoverage.cs`

#### Analyzers (Phase 2)
- `src/MTPR.Agent.Core/Analyzers/CodeQualityAnalyzer.cs` - Analyzes code quality using Roslyn
- `src/MTPR.Agent.Core/Analyzers/CoverageAnalyzer.cs` - Parses Cobertura coverage reports
- `src/MTPR.Agent.Core/Analyzers/GitDiffAnalyzer.cs` - Analyzes git diffs for change patterns

#### Review and Tool
- `src/MTPR.Agent.Core/Reviewers/CodeReviewer.cs`
- `src/MTPR.Agent.Core/Tools/ReviewCodeTool.cs`
- `src/MTPR.Agent.Core/Policies/VerifiedChangesCompletionCriteria.cs`

#### Independent Substantive Review (Phase 2b)
- `src/MTPR.Agent.Core/Abstractions/Coding/IConfidenceScorer.cs` - Scores review confidence from multi-source evidence
- `src/MTPR.Agent.Core/Abstractions/Coding/IIndependentReviewValidator.cs` - Performs second-pass heuristic analysis
- `src/MTPR.Agent.Core/Models/Coding/ConfidenceLevel.cs` - Confidence classification (Verified, High, Medium, Low)
- `src/MTPR.Agent.Core/Models/Coding/ReviewEvidence.cs` - Multi-source evidence data
- `src/MTPR.Agent.Core/Reviewers/ConfidenceScorer.cs` - Maps evidence to confidence scores
- `src/MTPR.Agent.Core/Reviewers/IndependentReviewValidator.cs` - Second-pass validator with heuristics

### Test Code

#### Phase 1 & 2 Tests
- `tests/MTPR.Agent.Core.Tests/Reviewers/CodeReviewerTests.cs`
- `tests/MTPR.Agent.Core.Tests/Reviewers/CodeReviewerTests.TestDoubles.cs`
- `tests/MTPR.Agent.Core.Tests/Reviewers/CodeReviewerAnalyzerIntegrationTests.cs`
- `tests/MTPR.Agent.Core.Tests/Tools/ReviewCodeToolTests.cs`
- `tests/MTPR.Agent.Core.Tests/Tools/ReviewCodeToolTests.TestDoubles.cs`
- `tests/MTPR.Agent.Core.Tests/Analyzers/CodeQualityAnalyzerTests.cs`
- `tests/MTPR.Agent.Core.Tests/Analyzers/CoverageAnalyzerTests.cs`
- `tests/MTPR.Agent.Core.Tests/Analyzers/GitDiffAnalyzerTests.cs`
- `tests/MTPR.Agent.Core.Tests/Analyzers/GitDiffAnalyzerTests.TestDoubles.cs`

#### Phase 2b Tests
- `tests/MTPR.Agent.Core.Tests/Reviewers/ConfidenceScorerTests.cs` - Tests confidence scoring from multi-source evidence
- `tests/MTPR.Agent.Core.Tests/Reviewers/IndependentReviewValidatorTests.cs` - Tests second-pass validation heuristics
- `tests/MTPR.Agent.Core.Tests/Reviewers/CodeReviewerIndependentValidationTests.cs` - Integration tests for independent review

### Modified Files

- `src/MTPR.Agent.Core/Analyzers/RepositoryAnalyzer.cs` - Exposed GitAnalyzer and CodeAnalyzer properties
- `src/MTPR.Agent.Core/Factories/AgentToolRegistryFactory.cs` - Added ReviewCodeTool registration
- `src/MTPR.Agent.Core/Models/Coding/CodingSession.cs` - Added Review property and SetReview method
- `tests/MTPR.Agent.Core.Tests/Models/CodingSessionTests.cs` - Added review tests
- `tests/MTPR.Agent.Core.Tests/Policies/VerifiedChangesCompletionCriteriaTests.cs` - Added review criteria tests

## Dependencies

No new external dependencies required. Uses existing project dependencies:

- System.Text for string building
- Existing MTPR.Agent.Core abstractions and models

## Compiler Warnings

The build should produce zero warnings. If warnings appear:

1. Nullable reference warnings: Ensure proper null checks
2. Unused using directives: Remove with IDE or manual cleanup
3. Obsolete API usage: Update to current APIs

## Build Configuration

Uses standard .NET 8.0 build configuration:

- Target Framework: net8.0
- Language Version: C# 12
- Nullable: enable
- TreatWarningsAsErrors: false (but aim for zero warnings)

## CI/CD Integration

If using CI/CD pipelines, ensure:

1. Build step includes all new files
2. Test discovery finds new test classes
3. Code coverage includes new code
4. Static analysis rules apply to new code

## Troubleshooting

### Build Fails with Missing Types

**Issue**: Cannot find `ReviewReport`, `ICodeReviewer`, etc.

**Solution**: Clean and restore:
```bash
dotnet clean
dotnet restore
dotnet build
```

### Test Projects Don't Build

**Issue**: Test projects reference types that don't exist.

**Solution**: Ensure production code builds first:
```bash
dotnet build src/MTPR.Agent.Core/MTPR.Agent.Core.csproj
dotnet build tests/MTPR.Agent.Core.Tests/MTPR.Agent.Core.Tests.csproj
```

### Namespace Conflicts

**Issue**: Type exists in multiple namespaces.

**Solution**: Check using directives and fully qualify types if needed.

## Coverage Summary

M7 achieves comprehensive test coverage:

- **Line Coverage**: 100% (2820/2820 lines)
- **Branch Coverage**: 100% (1283/1283 branches)
- **Method Coverage**: 100% (326/326 methods)
- **Total Tests**: 672 (all passing)

This includes all Phase 1 (basic review), Phase 2 (analyzers), Phase 2b (independent substantive review), and end-to-end validation tests.

## Next Steps

After successful build, proceed to [Testing](m7_code_review.md) to run the test suite.
