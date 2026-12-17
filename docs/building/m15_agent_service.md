# M15 — Agent Service: Building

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
- This milestone adds four projects under `src/` and three test projects:

| Project | Output |
|---|---|
| `src/MTPR.Agent.Hosting` | The session host, a library |
| `src/MTPR.Agent.Client` | The client library, which refers to nothing of the agent |
| `src/MTPR.Agent.Service` | The agent service, an executable |
| `src/MTPR.Agent.Cli` | The console client, an executable |
| `tests/MTPR.Agent.Hosting.Tests`, `tests/MTPR.Agent.Service.Tests`, `tests/MTPR.Agent.Cli.Tests` | Their tests |

- The service and the tests that start it use the shared framework of ASP.NET Core, which every .NET SDK brings. No package is new.
- The evaluation runner refers to the service and runs it inside its own process with `--through-service`, so its output holds the service as well.
- Nothing is generated during the build. The service writes its data directory and its endpoint file when it runs, in the application data of the user unless it is told otherwise.
- The build needs no configuration file, no environment variable and no key of a provider.
- On Windows a build fails while the service or the console client runs from the same output, because the running program holds its files. Stop it before building.

## Running from a build

```bash
dotnet run --project src/MTPR.Agent.Service -- --settings ~/mtpr/agent.json
dotnet run --project src/MTPR.Agent.Cli -- status
```

or, from the output of a build, `dotnet src/MTPR.Agent.Service/bin/Release/net10.0/MTPR.Agent.Service.dll` and `dotnet src/MTPR.Agent.Cli/bin/Release/net10.0/MTPR.Agent.Cli.dll`. The options are described in the [operations guide](../operations/m15_agent_service.md).

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project.
- `Directory.Packages.props` pins every package version centrally.
- `.editorconfig` defines the code style that the build enforces.

## Build in CI

The workflows of M14 build the new projects with everything else, because they are part of the solution:

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Build, test and coverage (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Replay of the validation rounds (`.github/workflows/replay.yml`) | Windows | Started by hand; the input `through service` replays every run through the agent service |

What the workflows test after the build is described in the [testing guide](../testing/m15_agent_service.md).
