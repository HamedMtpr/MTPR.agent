# M17 — Verified Workflows: Building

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
- This milestone adds no project and no package. It changes the core, the session host and the evaluation runner, adds the scenario `verify-modules` with its sample, and adds tests to their test projects.
- Nothing is generated during the build, and the build needs no configuration file, no environment variable and no key of a provider. Both experiments are switched off unless they are chosen: `verify_change` by the setting `verifyChange`, and the workflow by its name.

## Build in CI

The workflows of M14 build the changes with everything else, because they are part of the solution:

| Workflow | Runs on | Triggers |
|----------|---------|----------|
| Build, test and coverage (`.github/workflows/ci.yml`) | Ubuntu, Windows and macOS | Pushes to `main`, `M*` and `temp/**` branches, and pull requests to `main` |
| Replay of the validation rounds (`.github/workflows/replay.yml`) | Windows | Started by hand; the recordings of M14 replay with `verify_change` switched off, as they were made |

The scenario `verify-modules` builds and tests two modules with the real SDK in its sample run and in its workflow run, so the tests of the evaluation take a little longer.

What the workflows test after the build is described in the [testing guide](../testing/m17_verified_workflows.md).
