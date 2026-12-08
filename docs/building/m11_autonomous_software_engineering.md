# M11 — Autonomous Software Engineering: Building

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
- This milestone adds no project and no package, so no new restore source or tool is needed. Reading coverage reports, project files and test results uses what the .NET SDK and the solution already provide.
- Nothing is generated during the build. Checkpoints, test evidence and pull request descriptions are written while the agent runs, and never into the repository of the agent.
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

What the workflows test after the build is described in the [testing guide](../testing/m11_autonomous_software_engineering.md).
