# M14 — Live Model Validation: Building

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
- This milestone adds a second tool beside the sources of the agent, under `tools/`, and a test project for it. Both are part of the solution, so the two commands build them with everything else.
- The tool is an executable. The projects of the agent do not refer to it, and it is not part of what a host of the agent ships. It refers to the agent, to the providers and to the provider simulator, so its output holds all of them.
- No package is new.
- The scenarios of the evaluation lie under `evaluation/`. They are small repositories with project files of their own, and they are data: they are not part of the solution, and the two commands neither restore nor build them. A run copies a scenario to a directory outside of the repository and builds it there.
- The projects of the scenarios name the packages of this repository in the same versions. The restore of the solution therefore puts everything that a run needs into the package cache of the machine, and a run needs no network.
- Nothing is generated during the build. The directories of the runs, with their workspaces, logs and reports, are written while the tool runs, outside of the repository unless a developer names a path inside it.
- The build needs no configuration file, no environment variable and no key of a provider.
- On Windows a build fails while a tool runs from the same output, because the running tool holds its files. Stop it before building.
- A clean build is rarely needed. If a stale output is suspected, run `dotnet clean` and build again.

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project, including the tools.
- `Directory.Packages.props` pins every package version centrally. A project of a scenario does not use it: it names its versions itself, because it is built outside of the repository.
- `.editorconfig` defines the code style that the build enforces.

## Build in CI

Two workflows build the solution with the same two commands, in the Release configuration.

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Build, test and coverage (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Replay of the validation rounds (`.github/workflows/replay.yml`) | Windows | Started by hand |

Each job checks out the repository, installs the .NET SDK, restores and builds. A failed build fails the job before any test runs. The tool and its tests are built because they are part of the solution, and the scenarios are checked out with the repository.

- **Every system builds and tests once.** The job of a system builds the solution, runs every test once with coverage, writes the coverage report, uploads the results, and fails below 100% line and branch coverage. Before M14 a second workflow built and tested the solution on Ubuntu again, only to measure the coverage.
- **The actions** are those that run on Node 24: `actions/checkout@v7`, `actions/setup-dotnet@v6` and `actions/upload-artifact@v7`.
- **The SDK** is the newest .NET 10 SDK that `actions/setup-dotnet` installs, and the repository pins none with a `global.json`: without one, `dotnet` builds with the newest SDK that the runner has. The step "Show the .NET SDK" names the SDK of every run.
- **The replay** runs only when it is started by hand, in the Actions tab or with `gh workflow run replay.yml`. It builds the solution and replays the recordings of the validation rounds, which builds and tests the repository of every run. GitHub offers a workflow that is started by hand once the workflow lies on the default branch.

What the workflows test after the build is described in the [testing guide](../testing/m14_live_model_validation.md). How the tool is started and how the replay compares the rounds is described in the [operations guide](../operations/m14_live_model_validation.md).
