# M16 — Native Tool Calling: Building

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
- This milestone adds no project and no package. It changes the core, the three provider protocols, the provider simulator and the evaluation runner, and adds tests to their test projects.
- Nothing is generated during the build, and the build needs no configuration file, no environment variable and no key of a provider.

## Build in CI

The workflows of M14 build the changes with everything else, because they are part of the solution:

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Build, test and coverage (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Replay of the validation rounds (`.github/workflows/replay.yml`) | Windows | Started by hand; the recordings of M14 replay with the text protocol, in which they were made |

M16 runs every sample scenario in the native form as well, which doubled the time of the tests of the evaluation. CI therefore runs the tests of the core and of the evaluation after every other test project, as the [testing guide](../testing/index.md#measuring-coverage) explains.

What the workflows test after the build is described in the [testing guide](../testing/m16_native_tool_calling.md).
