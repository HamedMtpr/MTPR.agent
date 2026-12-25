# D2 — Agent Chat UI: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` reports `10.0.x`)
- Git on `PATH`
- Access to the package source for the first restore
- A desktop to run the application on: Windows, macOS, or Linux with X11. The build and the tests need no display
- On Linux the library `libfontconfig`, for the application and for its tests, which draw the window as the application does. A desktop has it, and a machine without one gets it on Debian and Ubuntu as the package `libfontconfig1`

## Local build

From the repository root:

```bash
dotnet restore
dotnet build --no-restore --configuration Release
```

- The build must finish without warnings. Warnings are treated as errors, and the code style rules are enforced during the build.
- This milestone adds no project and no package. A repository that was restored for D1 restores for D2 without a download. The differences and the formatted text of an answer are views of the application, and the highlighting of code, which needs new packages, belongs to D3.
- It works in the projects that exist:

| Project | What D2 adds to it |
|---|---|
| `src/MTPR.Agent.Core` | The conversation of several runs, the description of every tool call, approvals with the changes that they approve, and the automatic permission mode |
| `src/MTPR.Agent.Hosting`, `src/MTPR.Agent.Service`, `src/MTPR.Agent.Client`, `src/MTPR.Agent.Cli` | The messages of a session, its own settings, and what a client is told about tool calls, changes and results |
| `src/MTPR.Agent.Presentation`, `src/MTPR.Agent.Desktop` | The chat |
| `tools/MTPR.Agent.Evaluation`, `tools/MTPR.Agent.ProviderSimulator` | Scenarios of several messages, and a recording of every live run |

- On Windows a build fails while the application or its service runs from the same output, because a running program holds its files. Close the application before building.
- Avalonia collects anonymous usage data whenever a project that uses it is built, unless `AVALONIA_TELEMETRY_OPTOUT=1` is set. The [building guide of D1](d1_desktop_shell.md#build-time-telemetry-of-avalonia) describes it.

## Running from a build

```bash
dotnet run --project src/MTPR.Agent.Desktop
```

The application starts the agent service that the build put next to it. The [building guide of D1](d1_desktop_shell.md#the-service-next-to-the-application) describes how it gets there, and the [operations guide](../operations/d2_agent_chat_ui.md) how the chat is used.

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project.
- `Directory.Packages.props` pins every package version centrally. D2 does not change it.
- `.editorconfig` defines the code style that the build enforces.

## Build in CI

The workflows build everything that changed with everything else, because all of it is part of the solution:

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Build, test and coverage (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*`, `D*` and `temp/**` branches, and pull requests to `main` |
| Replay of the validation rounds (`.github/workflows/replay.yml`) | Windows | Started by hand. It replays the recorded round of conversations as well |

What the workflows test after the build is described in the [testing guide](../testing/d2_agent_chat_ui.md).
