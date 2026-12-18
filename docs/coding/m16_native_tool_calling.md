# M16 — Native Tool Calling: Coding

- [Back to index](index.md)

## Scope

M16 lets the agent call its tools in the native form of every provider that offers one, and keeps the text protocol of M2 as the fallback. The loop, the tools, the permissions, the completion check and the review do not change. This guide describes how the code is built up and why. How the form is chosen and how the comparison is run is described in the [operations guide](../operations/m16_native_tool_calling.md), and what the tests establish in the [testing guide](../testing/m16_native_tool_calling.md).

## The two forms

| | Text protocol | Native form |
|---|---|---|
| Tools | Listed in the instructions with their schemas | Sent with every request, in the form of the provider |
| A call | A fenced block named `tool_call` in the text of a reply | A structured call with an identifier of the provider |
| A result | A `tool_result` element in one user message for all calls of a reply | A message of the role `Tool` for every call, bound to it by its identifier |
| The instructions | Describe how a tool is called | Say that the tools come with the conversation |
| A call that cannot be read | A block that is not JSON or names no tool | Arguments that are no JSON object, or a call without a name |

The setting `toolCalls` chooses `text`, `native` or `auto`. `auto` starts in the native form and goes on with the text protocol for the rest of a run whose service refuses the tools of its first request.

## The model of a request and of an answer

- `LanguageModelRequest.Tools` holds the definitions of the tools in the native form, and is empty in the text protocol. `LanguageModelRequest.Purpose` says what a call is for: `ModelCallPurposes.Agent` for the loop and `ModelCallPurposes.Review` for the independent reviewer.
- `NativeToolCall` is a call as the model wrote it: the identifier of the provider, the name, and the arguments as JSON text. The arguments stay text, so that arguments that are no JSON object can be answered as a call that cannot be read, and so that the call goes back to the provider unchanged. `Signature` keeps what a provider asks to get back with a call, the thought signature of Gemini.
- `ChatMessage` carries the calls of a message of the model in `ToolCalls`, and a message of the new role `ChatRole.Tool` carries `ToolCallId`, `ToolName` and `IsError`. Every other message is what it was.
- `LanguageModelResponse.ToolCalls` holds the calls of an answer, and `FinishReason.ToolCalls` says that the model stopped to call tools.
- A stream carries the parts of the calls in `LanguageModelChunk.ToolCalls`. A `ToolCallDelta` has the position of its call, and `ToolCallDelta.Assemble` puts the parts of a stream together.
- `TokenUsage.CachedPromptTokens` and `TokenUsage.ReasoningTokens` hold what a provider reports about its cache and the reasoning of its model. A value that a provider does not report is `null`, not zero.

## The loop

`AgentRunner` reads the form from `AgentOptions.ToolCalls`, and `AgentExecutionState.ToolCalls` holds the form of the run.

- **Request.** The request of the loop carries the tools in the native form and none in the text protocol, and its purpose is `agent`. A request of the text protocol is the request that the agent sent before M16, so the recordings of M14 replay without a departure.
- **Calls.** In the native form an answer with calls is added to the conversation as it came. Every call is executed under the identifier of the agent, `call-<iteration>-<position>`, so that the events and the audit log look as they do in the text protocol; the identifier of the provider binds the result. The result goes back as a message of the role `Tool`: the status on the first line and the output after it, marked as an error when the call did not succeed.
- **Calls that cannot be read.** A call without a name, or with arguments that are no JSON object, is not executed. It is answered with what is wrong, bound to its identifier, because a provider refuses a conversation in which a call has no result, and a warning is logged, which the evaluation counts as a call that cannot be read. Arguments that are empty are no arguments.
- **Text.** In the native form the text of a reply is never read for calls. A reply that writes a block of the text protocol, or the markup of another protocol, is answered with `ToolCallAttempt.NativeForm`: nothing was executed, and the tools are called through the tool calling of the conversation. It counts as an iteration without a successful tool call.
- **Content filter.** A response that the service ended with its content filter is not used in either form: neither its text nor its calls, which can be cut off or be what was withheld. The run fails and says so.
- **Final answer.** A reply without calls is the final answer, as in the text protocol, and the completion check decides about it. The reminder after a final answer that came too early names the tool calling of the conversation instead of the block.
- **Fallback.** With `auto`, a first request that the service refuses with `400` or `422` before the model answered anything is a refusal of the tools. The run logs `NativeToolsRefused`, starts its conversation again with the instructions of the text protocol and the task, and sends it again without tools. Any other failure ends the run as before.
- **Compaction.** `ConversationCompactor` counts the arguments of the calls of a message as part of the conversation. The long arguments of an earlier call are replaced by a note that is still a JSON object, because a provider reads the arguments as one; a long result is shortened as any message is.

`SystemPromptBuilder.Build` takes the form: in the text protocol it describes the block and lists the tools as before, and in the native form it says that the tools come with the conversation and lists none. `CodingSystemPromptBuilder` passes the form on and adds its workflow in either form.

## The providers

| | Chat completions (OpenAI, GapGPT, OpenAI-compatible servers) | Messages (Anthropic) | Generate content (Google) |
|---|---|---|---|
| Tools | `tools` of the type `function` with `parameters` | `tools` with `input_schema` | `tools` with `functionDeclarations` and `parametersJsonSchema` |
| Calls of the model | `tool_calls` of the message, `content` null without text | `tool_use` blocks after a `text` block | `functionCall` parts with `id` and the `thoughtSignature` |
| Results | One message of the role `tool` with `tool_call_id` for every call | The `tool_result` blocks of one user message, `is_error` for a failure | The `functionResponse` parts of one entry, `output` or `error` |
| Finish | `tool_calls` | `tool_use` | `STOP` of an answer or of a stream with calls, because the service ends every answer so; another end, such as a filter or the token limit, stays what the service says |
| Stream | The identifier and the name first, then pieces of the arguments | `content_block_start` and `input_json_delta` | Whole calls with the parts of the answer |
| Cache and reasoning | `prompt_tokens_details.cached_tokens`, `completion_tokens_details.reasoning_tokens` | `cache_read_input_tokens`; the prompt tokens count the tokens of the cache as well | `cachedContentTokenCount`, `thoughtsTokenCount`, which count as completion tokens |

A provider that is given no tools sends what it sent before M16. The schema of a tool goes to Google as `parametersJsonSchema`, which takes JSON schema as it is; `parameters` takes a part of OpenAPI without `additionalProperties`, which the schemas of the agent use. Anthropic and Google read the arguments of a call as an object, so arguments that are none go back as an empty object.

## The measurement

`MeteredLanguageModel` passes the purpose of a request to `RunMonitor`, which writes it into the entry `model.called` of the audit log together with `cachedPromptTokens` and `reasoningTokens` when the provider reported them. A value that is unknown is left out. The estimate of a provider that reports no usage counts the definitions of the tools and the calls of the conversation and of the answer.

## The provider simulator

A responder answers in the text form, and a recording keeps the text form, whichever form the agent speaks.

- **Requests.** Every protocol accepts the tools, the calls and the results of its native form. `NativeCalls` reduces a call to a block of the text protocol with the identifier of the provider, and a result to a `tool_result` element with the identifier of its call and the name of its tool when the protocol carries it. A result is a message of the new role `tool`. `OfferedTool` reads the tools of a request in the three forms, and `RequestJson.Tools` refuses a tool that is no object or has no name.
- **Answers.** For a request that offers tools, `NativeCalls.Split` takes every block of an answer that names a tool out of its text and makes it a call of the protocol, with the identifier `call_<sequence>_<position>`, which is the same in every run that sends the same requests. A block that cannot be read stays in the text, where the agent finds it. The protocols write the calls of a complete answer and of a stream in their own form.
- **Responder.** `show` and `next` list the tools that a request offers, with their schemas, and say how to answer a call, because the instructions of the native form list none.
- **Recordings.** A recording keeps the form of its run: an exchange whose request offered tools is marked `offeredTools`, and the results of native calls are messages of the role `tool`. `Recording.ToolCalls` is `native` when a request offered tools or a result is such a message, so also for a native run that ended before the first result went back; `text` otherwise; and `null` for a script, whose answers fit either form. An imported request has no body of its own, so the store keeps the mark in its parameters, and the run is written again as it was imported.

## The evaluation runner

- The form of a run comes from its settings, so `--settings` with `toolCalls` chooses it for every run of a command.
- A recording replays in the form in which it was made: `IModelSource.BeginAsync` returns the form of the recording, and the runner writes it into `host.json`, after the settings of the command. A script takes the form of the settings, so every sample runs in either form.
- `result.json` holds `toolCalls`, the form that the settings chose, and the usage holds the cached and the reasoning tokens, the calls and the tokens of the reviewer, which `AuditFacts` reads from the entries `model.called`, and the runs that fell back to the text protocol, which `EventRecorder` counts.
- The report shows the form of every run and a table of the tokens: the prompt, the cached, the completion and the reasoning tokens, and the calls and the tokens of the reviewer.

## The changes that a command makes

The comparison showed a defect that does not depend on the form. `ChangeTrackingTool` finds what a command such as `run_command` changed by comparing the content of the workspace before and after it, and it recorded the output of a build that a model started that way as changes of the task. `ReviewChangeInputCollector` refuses a changed path that Git ignores, because the review reads the changes from Git, so every review and every coverage of that task failed until its iteration limit.

`ChangeTrackingTool` now asks Git with `git check-ignore` which of the changes that it found Git ignores, and leaves them out. Git leaves out the files that it tracks, so a tracked file is a change whatever the rules of Git say about its name. The paths go to Git in parts that stay below the limit of a command line, with `core.quotePath` off so that a path comes back as it was given. When Git cannot tell, cannot be asked, or the run is cancelled, every change is recorded, as before. A change that a tool names by its path is recorded as it is, so an edit of an ignored file is still refused by the review.

## Design decisions

- **One conversation for both forms.** `ChatMessage` carries the calls and the results in optional members instead of a second model, so the text protocol, the compaction, the checkpoints and every caller that builds messages stay as they were.
- **The identifiers of the agent in the events.** The calls of both forms are numbered by the agent, and the identifier of the provider lives in the conversation only.
- **The calls of one answer run one after the other**, as in the text protocol, because a call can depend on an approval or on the change of an earlier one.
- **No strict schema of a provider.** The arguments are checked against the schema of the tool by the agent in either form, and a strict schema of OpenAI would need every property to be required.
- **A recording keeps the text form.** The simulator translates the answers for a request that offers tools, so a responder, a script and a recording serve both forms, and the recordings of M14 stay as they are.

## Limitations

- A server that ignores the tools of a request without refusing it leaves a model in the native form without a way to call a tool; such a server needs `toolCalls: text`.
- Only a refusal of the first request with `400` or `422` counts as a refusal of the tools.
- The live behavior of the native form was compared with GapGPT only; Anthropic and Google are covered by their protocols in the tests and the simulator.
