# M4 — Repository Intelligence: Coding

- [Back to index](index.md)

## Flow

```text
Path → RepositoryScanner → SolutionParser / ProjectParser → SourceTreeAnalyzer → GitAnalyzer → RoslynCodeAnalyzer → RepositoryInfo
```

`RepositoryAnalyzer` implements `IRepositoryAnalyzer` and combines the parts below into one `RepositoryInfo`.
`AnalyzeRepositoryTool` exposes the analysis to the agent as the `analyze_repository` tool.
The tool validates the path through `IPathPolicy` before any analysis starts.

## Components

| Component | Responsibility |
| --- | --- |
| `RepositoryScanner` | Walks the repository and collects files. Skips `.git`, `.vs`, `.idea`, `bin`, `obj` and `node_modules`. |
| `SolutionParser` | Finds `.sln` and `.slnx` files and lists their project references. |
| `ProjectParser` | Reads `.csproj`, `.fsproj` and `.vbproj` files: target frameworks, package references, project references and test-project indicators. |
| `SourceTreeAnalyzer` | Builds the source tree summary (file counts, folders). |
| `RoslynCodeAnalyzer` | Parses C# files with `Microsoft.CodeAnalysis.CSharp` and reports declared type names, kinds and namespaces. |
| `GitAnalyzer` | Reads branch, last commits and status through `ICommandRunner`. Returns `GitInfo.NotRepository` when git is unavailable or the folder is not a repository. |
| `RepositoryPath` | Normalizes and validates repository paths. |
| `RepositoryAnalysisOptions` | Limits analysis work. `DefaultMaxSourceFiles` is 500. |

## Models

`RepositoryInfo` aggregates `SolutionInfo`, `ProjectInfo` (with `PackageReferenceInfo`), `SourceTreeInfo`,
`GitInfo` and source-file summaries containing `TypeSummary` entries.

## Tool

`AnalyzeRepositoryTool` (`Tools/`) returns the analysis as JSON. The result is serialized with `System.Text.Json` (web defaults).
Its optional `path` argument defaults to `.` (the workspace root) and must resolve within the workspace. For example,
an agent can request an analysis with:

````text
```tool_call
{"name":"analyze_repository","arguments":{"path":"."}}
```
````

By default, Roslyn analyzes at most the first 500 C# source files in the scanner's sorted file list. Configure
`RepositoryAnalysisOptions.MaxSourceFiles` through the factory's `analysisOptions` argument to change this limit.
The source tree counts all scanned files, even when the C# analysis is limited.

Project files are read as XML without MSBuild evaluation. Imported or inherited properties, conditions, property
expansion and centrally managed package versions are therefore not resolved; the results describe declarations in
the project file rather than the evaluated build. Test-project detection uses `IsTestProject` or known test package
prefixes. Roslyn analysis is syntactic and does not include members or semantic relationships.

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
