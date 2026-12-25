# M3 — Agent Execution Loop: Coding

- [Back to index](index.md)

## Flow

```text
Task → Reason → Select Tool → Execute Tool → Observe Result → Reason Again → Continue
```

`AgentRunner` implements `IAgentRunner`. Each iteration sends the conversation to the language model,
parses tool calls from the reply, executes them through `IToolExecutor`, and appends the results
to the conversation as a user message.

## Tool calling protocol

Providers expose no native tool calling in `ILanguageModel`, so the protocol is text based.
The model writes fenced `tool_call` blocks with a JSON object (`name`, `arguments`).
`SystemPromptBuilder` explains the protocol and lists the tools; `ToolCallParser` extracts the calls;
`ToolResultFormatter` renders `<tool_result>` and `<tool_error>` elements for the next request.

## Completion detection

A reply without any `tool_call` block is the final answer and ends the run with `Succeeded`.
The runner always receives `ICompletionCriteria` and `CodingSession` (see [M5](m5_autonomous_coding.md)), so a final answer is accepted only if no criterion is unmet.
Otherwise a warning listing the unmet criteria is added to the conversation and the loop continues until the criteria are met or a stop condition is reached.
Since M14 an answer that is not accepted counts as an iteration without a successful tool call, so a model that answers the same again and again ends its run.
Use a criteria that is always met when no verification is needed.
A reply with only malformed blocks is not final: the errors are returned to the model.
Since M14 the same holds for a reply that calls a tool in the form of another tool protocol: it names a tool of the agent in markup or in JSON, or holds a block that is named almost like a tool call. The model is told that nothing was executed and how a tool is called.
Since D2 the model also hears of such a call when it stands beside calls that the agent reads: those are executed, and the model is told that this one was not.

## Stop conditions

| Condition | Status |
| --- | --- |
| Final answer | `Succeeded` |
| `AgentOptions.MaxIterations` reached | `IterationLimitReached` |
| `AgentOptions.MaxConsecutiveFailures` iterations in a row without a successful tool call: tool calls that failed, were refused or could not be read, and final answers that were not accepted | `Failed` |
| Model error, empty reply, content filter, truncated final answer | `Failed` |
| Cancellation token cancelled | `Cancelled` |

Tool failures (including denied or unknown tools) never throw; they are fed back to the model. Since M14 the answer to an unknown tool names the tools that exist.

## Execution state and logging

`AgentExecutionState` tracks the conversation, iteration, tool call count, consecutive failures and
token usage. `IAgentLogger` receives `AgentEvent` entries; `NullAgentLogger` is the no-op default.

## Types

| Folder | Types |
| --- | --- |
| Abstractions/Agents | `IAgentRunner`, `IAgentTask`, `IToolCallParser`, `ISystemPromptBuilder`, `IToolResultFormatter`, `IAgentLogger` |
| Builders | `SystemPromptBuilder` |
| Formatters | `ToolResultFormatter` |
| Loggers | `NullAgentLogger` |
| Models/Agents | `AgentEvent`, `AgentEventKind`, `AgentExecutionState`, `AgentResult`, `AgentStatus`, `AgentTask`, `ToolCallParseResult` |
| Options | `AgentOptions` |
| Parsers | `ToolCallParser` |
| Runners | `AgentRunner` |
