# Testing

- [Back to index](../../README.md)

This document describes how to test the project.

## Measuring coverage

Run the complete solution and check that the command succeeds and that each actual test project reports tests. `Mtpr.TestUtilities` is a shared helper library and can produce an empty report; an empty report, or an overall count of zero tests, is not evidence of coverage. A build or test failure invalidates the run even if report files were written.

```bash
dotnet test MTPR.Agent.slnx --configuration Release --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory TestResultsCoverage
reportgenerator "-reports:TestResultsCoverage/**/coverage.cobertura.xml" "-targetdir:TestResultsCoverage/report" "-reporttypes:Html;Cobertura;TextSummary" "-assemblyfilters:+MTPR.Agent.*"
```

The second command requires the ReportGenerator .NET tool. Use a fresh results directory for each run so old reports do not inflate coverage. Open `TestResultsCoverage/report/index.html` for the merged report. Merging matters because multiple test projects exercise shared production assemblies; the filter omits the helper library, not production assemblies and not the two tools, the provider simulator and the evaluation runner, which are measured like them. Check the report contains all twelve production assemblies that are measured, the two tools, and nonzero coverable line and branch counts. Generated code is excluded by `coverlet.runsettings`, and so is what is marked with `ExcludeFromCodeCoverage`: the two methods whose branches depend on the operating system, and the assembly of the views of the desktop application, `MTPR.Agent.Desktop`, whose view models in `MTPR.Agent.Presentation` are measured like every other assembly.

Line coverage is the fraction of coverable lines executed; branch coverage is the fraction of instrumented branches taken. Both are useful indicators, not proofs of correctness. In CI, the job of every system, Ubuntu, Windows and macOS, fails below 100% line or branch coverage. Historical milestone percentages apply only to their recorded revisions.

CI runs the tests in two parts with the same settings and merges their coverage. xUnit v3 gives up on a test process that does not answer within 60 seconds, and the tests of the core and of the evaluation, which start builds and programs, kept a Windows runner so busy that the process of another project did not answer in time. So every other test project runs first, with a filter that leaves out the tests of those two, and then the core and the evaluation run together.

## Tests that run the real SDK

The tests with the `RealDotnet` category build and test sample projects with the real .NET SDK, and some of them use Git. They need both on `PATH` and the packages of the solution in the local package cache, so restore the solution first.

```bash
dotnet test MTPR.Agent.slnx --filter "Category=RealDotnet"
dotnet test MTPR.Agent.slnx --filter "Category!=RealDotnet"
```

The first command runs only these tests, the second one every other test. These tests take most of the time of a run, and how long they take depends on the machine and on what else it is doing. One time limit of fifteen minutes, shared by all of them, stops a test that hangs. It does not measure performance.

The tests also run under a coverage tool that attaches a profiler to the test process, as the test runners of an IDE do. The commands that the agent starts run without that profiler, so the sample projects are built and tested at their usual speed.

## End-to-end tests

The tests with the `EndToEnd` category run the agent as a host assembles it, on a sample repository, with a scripted model. Most of them build and test the sample with the real SDK and carry the `RealDotnet` category as well; the others need only Git.

```bash
dotnet test MTPR.Agent.slnx --filter "Category=EndToEnd"
dotnet test MTPR.Agent.slnx --filter "Category=EndToEnd&Category!=RealDotnet"
```

The first command runs the whole suite, the second one the part of it that does not build anything.

## Tests that run the provider simulator

The tests of the provider simulator start it on a free port of the local machine, call it with the providers of the agent, and keep its database in a temporary directory. They need no key and no network beyond the local machine, and they carry no category of their own.

```bash
dotnet test tests/MTPR.Agent.ProviderSimulator.Tests
```

A few of them wait on purpose, for a provider that asks for a wait and for a provider that loses its patience, so the project takes longer than its number of tests suggests.

## Tests that run the evaluation

The tests of the evaluation runner run its commands as the program does, with the agent assembled as a host assembles it and the provider simulator as the model. They keep their runs in a temporary directory and need no key.

```bash
dotnet test tests/MTPR.Agent.Evaluation.Tests
dotnet test tests/MTPR.Agent.Evaluation.Tests --filter "Category!=RealDotnet"
```

The first command runs all of them. The tests that run a scenario of the repository with its sample, and the regression tests whose recordings build and test, compile the repository of a scenario with the real SDK and carry the `RealDotnet` category; the second command leaves them out. The scenarios, their samples and the regression recordings lie under `evaluation/` and are read from there, so these tests run from a checkout of the repository.

## Tests that run the agent service

The tests of the agent service and of the console client start the service inside the test process, on the loopback address and a free port, with a data directory in a temporary directory, and a scripted model answers its runs. They need no key and no network beyond the local machine, and they carry no category of their own.

```bash
dotnet test tests/MTPR.Agent.Hosting.Tests
dotnet test tests/MTPR.Agent.Service.Tests
dotnet test tests/MTPR.Agent.Cli.Tests
```

The tests of the evaluation that run a scenario with `--through-service` start a service for every run in the same way.

## Tests of the desktop application

The tests of the presentation run the view models against a service inside the test process, with a scripted model. The tests of the desktop application open its window on the headless platform of Avalonia, which needs no display; the application starts the agent service as a process of its own, and the provider simulator stands in for the provider. They need no key and no network beyond the local machine. The scenario and the recording that they run lie under `evaluation/` and are read from there, so these tests run from a checkout of the repository.

```bash
dotnet test tests/MTPR.Agent.Presentation.Tests
dotnet test tests/MTPR.Agent.Desktop.Tests
```

With the environment variable `MTPR_DESKTOP_PICTURES` set to a directory, the tests of the desktop application save pictures of the window there. The assembly of the views is left out of the coverage; the view models that it shows are covered completely.

## Table of Contents

- [M0 — Project Foundation](m0_project_foundation.md)
- [M1 — LLM Integration](m1_llm_integration.md)
- [M2 — Tool System](m2_tool_system.md)
- [M3 — Agent Execution Loop](m3_agent_execution_loop.md)
- [M4 — Repository Intelligence](m4_repository_intelligence.md)
- [M5 — Autonomous Coding](m5_autonomous_coding.md)
- [M6 — Git Integration](m6_git_integration.md)
- [M7 — Code Review](m7_code_review.md)
- [M8 — Extension System](m8_extension_system.md)
- [M10 — Advanced Context](m10_advanced_context.md)
- [M11 — Autonomous Software Engineering](m11_autonomous_software_engineering.md)
- [M12 — Production Readiness](m12_production_readiness.md)
- [M13 — Provider Simulator](m13_provider_simulator.md)
- [M14 — Live Model Validation](m14_live_model_validation.md)
- [M15 — Agent Service](m15_agent_service.md)
- [M16 — Native Tool Calling](m16_native_tool_calling.md)
- [M17 — Verified Workflows](m17_verified_workflows.md)
- [D1 — Desktop Shell and Live Run](d1_desktop_shell.md)
- [D2 — Agent Chat UI](d2_agent_chat_ui.md)
