# M4 — Repository Intelligence: Coding

- [Back to index](index.md)

## Flow

```text
Path → RepositoryScanner → SolutionParser / ProjectParser → SourceTreeAnalyzer → RoslynCodeAnalyzer → GitAnalyzer → RepositoryInfo
```

`RepositoryAnalyzer` implements `IRepositoryAnalyzer` and combines the parts below into one `RepositoryInfo`.
`AnalyzeRepositoryTool` exposes the analysis to the agent as the `analyze_repository` tool.
The tool validates the path through `IPathPolicy` before any analysis starts.

## Components

| Component | Responsibility |
| --- | --- |
| `RepositoryScanner` | Walks the repository and collects files. Skips `.git`, `.vs`, `.idea`, `bin`, `obj` and `node_modules`. |
| `SolutionParser` | Finds `.sln` and `.slnx` files and lists their project references. |
| `ProjectParser` | Reads `.csproj` files: target frameworks, package references, project references and `IsTestProject`. |
| `SourceTreeAnalyzer` | Builds the source tree summary (file counts, folders). |
| `RoslynCodeAnalyzer` | Parses C# files with `Microsoft.CodeAnalysis.CSharp` and summarizes types and members. |
| `GitAnalyzer` | Reads branch, last commits and status through `ICommandRunner`. Returns `GitInfo.NotRepository` when git is unavailable or the folder is not a repository. |
| `RepositoryPath` | Normalizes and validates repository paths. |
| `RepositoryAnalysisOptions` | Limits analysis work. `DefaultMaxSourceFiles` is 500. |

## Models

`RepositoryInfo` aggregates `SolutionInfo`, `ProjectInfo` (with `PackageReferenceInfo`), `SourceTreeInfo`
(with `SourceFileSummary` and `TypeSummary`) and `GitInfo`.

## Tool

`AnalyzeRepositoryTool` (`Tools/`) returns the analysis as JSON. The result is serialized with `System.Text.Json` (web defaults).

## Dependencies

- `Microsoft.CodeAnalysis.CSharp` 5.0.0 is added to `Directory.Packages.props` and `MTPR.Agent.Core.csproj`.

## Types

| Folder | Types |
| --- | --- |
| Abstractions/Repositories | `IRepositoryAnalyzer`, `IRepositoryScanner`, `ISolutionParser`, `IProjectParser`, `ISourceTreeAnalyzer`, `IGitAnalyzer`, `ICodeAnalyzer` |
| Analyzers | `RepositoryAnalyzer`, `SourceTreeAnalyzer`, `GitAnalyzer`, `RoslynCodeAnalyzer` |
| Models/Repositories | `RepositoryInfo`, `SolutionInfo`, `ProjectInfo`, `PackageReferenceInfo`, `SourceTreeInfo`, `SourceFileSummary`, `TypeSummary`, `GitInfo` |
| Options | `RepositoryAnalysisOptions` |
| Parsers | `SolutionParser`, `ProjectParser` |
| Paths | `RepositoryPath` |
| Scanners | `RepositoryScanner` |
| Tools | `AnalyzeRepositoryTool` |

## Tool registration

`AgentToolRegistryFactory` (`Factories/`) is the composition root for the built-in tools. It wires the repository
analyzer from its parts and registers `AnalyzeRepositoryTool` next to the file, git and command tools, so an agent
built from this registry can call `analyze_repository`.

The factory is static because this repository has no host project yet. A host with dependency injection can register
`AnalyzeRepositoryTool` directly instead.

## Remaining work

- Use the analysis in the M5 "Inspect Repository" step.
- Add a host project that composes the registry with dependency injection.
