# M10 — Advanced Context: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` reports `10.0.x`)
- Git on `PATH`

## Local build

From the repository root:

```bash
dotnet restore
dotnet build --no-restore --configuration Release
```

- The build must finish without warnings. Warnings are treated as errors, and the code style rules are enforced during the build.
- This milestone adds no project and no package, so no new restore source or tool is needed. The indexes use the C# parser that the solution already references.
- Nothing is generated or indexed during the build. The indexes are derived from the workspace while the agent runs.
- A clean build is rarely needed. If a stale output is suspected, run `dotnet clean` and build again.

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project.
- `Directory.Packages.props` pins every package version centrally.
- `.editorconfig` defines the code style that the build enforces.

## Build in CI

Two workflows build the solution with the same two commands, in the Release configuration.

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Cross-platform build and test (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Coverage gate (`.github/workflows/coverage.yml`) | Ubuntu | The same pushes and pull requests |

Each job checks out the repository, installs the .NET SDK, restores and builds. A failed build fails the job before any test runs. This milestone changes neither workflow.

What the workflows test after the build is described in the [testing guide](../testing/m10_advanced_context.md).
