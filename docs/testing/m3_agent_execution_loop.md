# M3 — Agent Execution Loop: Testing

- [Back to index](index.md)

## Scope

- `ToolCallParserTests`, `SystemPromptBuilderTests`, `ToolResultFormatterTests`, `AgentOptionsTests`.
- `AgentRunnerTests` runs the real parser, executor and registry against test doubles for the language model,
  tools and logger: success, multi-step, iteration limit, repeated failures, malformed calls,
  model errors, unusable replies and cancellation.
- `AgentRunnerIntegrationTests` (`IntegrationTest` trait) runs a multi-step coding task with real tools
  (`write_file`, `read_file`, `list_directory`) in a temporary workspace. The scripted language model
  requests three tool rounds and a final answer. The test checks the result, the approval count, the
  model request count and the file written to disk. The workspace is deleted after the test.

## Test doubles

`StubLanguageModel`, `ThrowingLanguageModel`, `SpyAgentLogger`, `FailingTool` and `StubApprovalService` in `TestDoubles`.

## Run

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```

## Coverage

```bash
dotnet test MTPR.Agent.slnx --configuration Release --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

`coverlet.runsettings` excludes generated code under `obj/` (for example `RegexGenerator.g.cs`) from the report.
Branch coverage of `MTPR.Agent.Core` source is 100% (344 of 344 branches in the latest report, generated code excluded).
The M3 validator and parser tests cover the enum, array `items`, and non-string `name` branches.
