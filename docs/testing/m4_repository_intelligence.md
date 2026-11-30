# M4 — Repository Intelligence: Testing

- [Back to index](index.md)

## Scope

- `RepositoryScannerTests`, `SolutionParserTests`, `ProjectParserTests`, `SourceTreeAnalyzerTests`,
  `GitAnalyzerTests`, `RoslynCodeAnalyzerTests`, `RepositoryAnalyzerTests`, `RepositoryAnalysisOptionsTests`.
- `AnalyzeRepositoryToolTests` covers the tool's success path and the path resolution behavior.
- `AgentToolRegistryFactoryTests` covers the composition root and the tool's execution through `ToolExecutor`.
- Tests use a temporary repository created by `RepositoryTestBase`, so no test depends on the real checkout.

## Test doubles

`ThrowingCommandRunner` and `SequenceCommandRunner` (queue of `CommandResult` values) in `TestDoubles`.


## Run

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```

## Coverage

```bash
dotnet test MTPR.Agent.slnx --configuration Release --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

`coverlet.runsettings` excludes generated code in two ways: by file (`**/obj/**/*.cs`) and by attribute
(`GeneratedCodeAttribute`, `CompilerGeneratedAttribute`). The attribute rule removes the `[GeneratedRegex]` output
from `ToolCallParser` (M3), which the file rule did not remove from the report.

With these exclusions, `MTPR.Agent.Core.Tests` reaches 100% line coverage (657/657) and 100% branch coverage
(203/203) for `MTPR.Agent.Core`. The generated `RegexGenerator.g.cs` files no longer appear in the report.

## Agent integration

`AgentToolRegistryFactoryTests` (`Factories/`) checks that the composition root registers `analyze_repository`. It also
runs the tool through `ToolExecutor` on a temporary workspace, the same path the agent uses, and checks the JSON output.
