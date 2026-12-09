# M13 — Provider Simulator: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` reports `10.0.x`)
- Git on `PATH`
- Access to the package source for the first restore

## Local build

From the repository root:

```bash
dotnet restore
dotnet build --no-restore --configuration Release
```

- The build must finish without warnings. Warnings are treated as errors, and the code style rules are enforced during the build.
- This milestone adds a tool beside the sources of the agent, under `tools/`, and a test project for it. Both are part of the solution, so the two commands build them with everything else.
- The tool is an executable. The projects of the agent do not refer to it, and it is not part of what a host of the agent ships.
- One package is new: the SQLite data library of the .NET platform. Its version is pinned centrally like every other one. It brings the native SQLite library for Windows, Linux and macOS, which the restore downloads once and the build copies next to the tool and next to its tests.
- The HTTP server of the tool is the shared framework of ASP.NET Core. It is part of the .NET SDK, so it needs no package and no workload.
- Nothing is generated during the build. The database of the tool and its recordings are written while the tool runs, never inside the build output unless a developer names a path there.
- The build needs no configuration file, no environment variable and no key of a provider.
- On Windows a build fails while the tool runs from the same output, because the running tool holds its files. Stop it before building.
- A clean build is rarely needed. If a stale output is suspected, run `dotnet clean` and build again.

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project, including the tool.
- `Directory.Packages.props` pins every package version centrally.
- `.editorconfig` defines the code style that the build enforces.

## Build in CI

Two workflows build the solution with the same two commands, in the Release configuration.

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Cross-platform build and test (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Coverage gate (`.github/workflows/coverage.yml`) | Ubuntu | The same pushes and pull requests |

Each job checks out the repository, installs the .NET SDK, restores and builds. A failed build fails the job before any test runs. This milestone changes neither workflow: the tool and its tests are built because they are part of the solution, and the package with the native library is restored for the system of each job.

What the workflows test after the build is described in the [testing guide](../testing/m13_provider_simulator.md). How the tool is started is described in the [operations guide](../operations/m13_provider_simulator.md).
