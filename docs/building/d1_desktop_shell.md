# D1 — Desktop Shell and Live Run: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` reports `10.0.x`)
- Git on `PATH`
- Access to the package source for the first restore
- A desktop to run the application on: Windows, macOS, or Linux with X11. The build and the tests need no display

## Local build

From the repository root:

```bash
dotnet restore
dotnet build --no-restore --configuration Release
```

- The build must finish without warnings. Warnings are treated as errors, and the code style rules are enforced during the build.
- This milestone adds two projects under `src/` and two test projects:

| Project | Output |
|---|---|
| `src/MTPR.Agent.Presentation` | The view models, a library that refers to the client library and to nothing of the agent |
| `src/MTPR.Agent.Desktop` | The desktop application, an executable, with the agent service in the directory `service` next to it |
| `tests/MTPR.Agent.Presentation.Tests`, `tests/MTPR.Agent.Desktop.Tests` | Their tests |

- New packages, all pinned in `Directory.Packages.props`:

| Package | Version | Used by | License |
|---|---|---|---|
| `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter` | 12.2.2 | The desktop application | MIT; the embedded Inter typeface is under the SIL Open Font License 1.1 |
| `Avalonia.Headless.XUnit` | 12.2.2 | The tests of the desktop application | MIT |
| `CommunityToolkit.Mvvm` | 8.4.2 | The presentation | MIT |

  Avalonia brings SkiaSharp, HarfBuzzSharp and the native libraries of the three systems with it. `NOTICE` names the components that the application is distributed with.
- The XAML of the views is compiled during the build, with compiled bindings, so a binding to a property that does not exist fails the build.
- The build needs no configuration file, no environment variable and no key of a provider.
- On Windows a build fails while the application or its service runs from the same output, because a running program holds its files. Close the application before building.

## Build-time telemetry of Avalonia

Avalonia collects anonymous usage data whenever a project that uses it is built. Its package `Avalonia.BuildServices`, which comes with Avalonia, sends one record for every build of `MTPR.Agent.Desktop` and of its tests: among other things the hashed name of the project, a random identifier of the machine that it keeps in the application data of the user, the operating system, the development environment, and whether the build ran in CI or was started by a coding agent. It reads no source code and no path, and it collects nothing while the application runs. The README of the package lists everything that is sent.

```bash
AVALONIA_TELEMETRY_OPTOUT=1 dotnet build --configuration Release
```

The environment variable `AVALONIA_TELEMETRY_OPTOUT=1` switches the collection off for a build. A build without a licence of Avalonia, as this project is built, is free to set it. The workflows of this repository do not set it.

## The service next to the application

The application contains no agent. It starts the agent service of M15 as a process of its own, and the build puts that service next to it:

```text
src/MTPR.Agent.Desktop/bin/Release/net10.0/
  MTPR.Agent.Desktop(.exe)          the application
  MTPR.Agent.Presentation.dll       its view models
  MTPR.Agent.Client.dll             the client library
  Avalonia*.dll, ...                the user interface
  service/
    MTPR.Agent.Service(.exe|.dll)   the agent service, with everything that it needs
```

- The desktop project names the service project with `ReferenceOutputAssembly="false"`, which builds the service first and links nothing of it. The target `CopyAgentService` copies the output of the service into `service/` after the build.
- `dotnet publish src/MTPR.Agent.Desktop` publishes the service into `service/` of the published application, for the same system and in the same way, by the target `PublishAgentService`.
- The application looks for the service in `service/` next to itself. The environment variable `MTPR_DESKTOP_SERVICE` names another program, or the library `MTPR.Agent.Service.dll` of another build.
- Installers and signing are not part of D1.

## Running from a build

```bash
dotnet run --project src/MTPR.Agent.Desktop
```

or, from the output of a build, `MTPR.Agent.Desktop` in `src/MTPR.Agent.Desktop/bin/Release/net10.0`. The options of the application are the options of the service that it starts, so an application that keeps its data apart from the service of the user is started like this:

```bash
dotnet run --project src/MTPR.Agent.Desktop -- --data ~/mtpr-desktop-data --endpoint-file none
```

How the application is used is described in the [operations guide](../operations/d1_desktop_shell.md).

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project.
- `Directory.Packages.props` pins every package version centrally.
- `.editorconfig` defines the code style that the build enforces.
- `src/MTPR.Agent.Desktop/Properties/AssemblyInfo.cs` leaves the assembly of the views out of the coverage; why is described in the [implementation details](../coding/d1_desktop_shell.md#coverage).

## Build in CI

The workflows build the new projects with everything else, because they are part of the solution:

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Build, test and coverage (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*`, `D*` and `temp/**` branches, and pull requests to `main` |
| Replay of the validation rounds (`.github/workflows/replay.yml`) | Windows | Started by hand |

The branches of the desktop track start with `D`, so the workflow names them since D1. The coverage step leaves `MTPR.Agent.Desktop` out of the measurement and of the report. What the workflows test after the build is described in the [testing guide](../testing/d1_desktop_shell.md).
