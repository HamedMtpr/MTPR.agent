# M8 — Extension System: Building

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
- This milestone adds no project and no package, so no new restore source or tool is needed. The extension system is part of `MTPR.Agent.Core` and uses the assembly loading of the runtime.
- A clean build is rarely needed. If a stale output is suspected, run `dotnet clean` and build again.

## Build configuration

- `Directory.Build.props` sets the target framework, nullable reference types, the analyzers, warnings as errors and deterministic builds for every project.
- `Directory.Packages.props` pins every package version centrally.
- `.editorconfig` defines the code style that the build enforces.

## Building an extension

An extension is not part of this solution. It is a class library of its own:

- It targets the framework of the agent and sets `EnableDynamicLoading`, so that its libraries are copied to the build output.
- It references `MTPR.Agent.Core` without copying it, because the host provides that assembly.
- Its build output, together with an `extension.json` manifest, is the installed extension.

The project file, the manifest and the installation folder are described in the [coding guide](../coding/m8_extension_system.md#writing-an-extension). The tests build such an extension with the SDK that runs them, so the build of an extension is verified on every platform that runs the tests.

## Build in CI

Two workflows build the solution with the same two commands, in the Release configuration.

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Cross-platform build and test (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Coverage gate (`.github/workflows/coverage.yml`) | Ubuntu | The same pushes and pull requests |

Each job checks out the repository, installs the .NET SDK, restores and builds. A failed build fails the job before any test runs. This milestone changes neither workflow.

What the workflows test after the build is described in the [testing guide](../testing/m8_extension_system.md).
