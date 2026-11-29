# M3 — Agent Execution Loop: Testing

- [Back to index](index.md)

## Scope

- `ToolCallParserTests`, `SystemPromptBuilderTests`, `ToolResultFormatterTests`, `AgentOptionsTests`.
- `AgentRunnerTests` runs the real parser, executor and registry against test doubles for the language model,
  tools and logger: success, multi-step, iteration limit, repeated failures, malformed calls,
  model errors, unusable replies and cancellation.

## Test doubles

`StubLanguageModel`, `ThrowingLanguageModel`, `SpyAgentLogger`, `FailingTool` in `TestDoubles`.

## Run

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```
