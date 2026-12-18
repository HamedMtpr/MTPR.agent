# M16 — Native Tool Calling: Testing

- [Back to index](index.md)

## Scope

The tests establish that the agent calls its tools in the native form of every provider and in the text protocol, that a run of the form `auto` goes on with the text protocol when its service refuses the tools, and that the provider simulator serves both forms. No test needs a key or a network beyond the local machine. How to run the tests is described in the [testing index](index.md).

## The loop

- In the native form the request carries the tools and the purpose `agent`, the instructions leave out the protocol of the text form, the calls run under the identifiers of the agent, and every result goes back bound to its call, with its status on the first line.
- A call without a name, or with arguments that are no JSON object, is answered as a call that cannot be read and does not run; a call with empty arguments runs without arguments. Three iterations in a row whose calls all fail stop the run.
- A reply that writes a call as text is answered with the form of the native calls and counts as an iteration without a successful call. A block in the text of a reply with native calls does not run.
- A response that the content filter withheld fails the run in either form, and none of its calls runs, a call that can be read neither.
- A final answer that comes too early is answered with the reminder of the native form. An answer without calls that is empty, or that the token limit cut off, fails the run.
- With `auto`, a refusal of the first request with `400` or `422` goes on with the text protocol: the conversation starts again with its instructions and the task, and the requests carry no tools any more. A refusal with another status, without a status, of a run of the form `native`, or after the model answered, fails the run.
- In the text protocol the request carries no tools and the instructions describe the block, as before.

## The model and the setting

- A conversation keeps the native calls of a message and the results of the role `Tool`, with their identifiers, and refuses what they need and lack. The compaction counts the arguments of the calls, replaces long arguments of an earlier call with a note that is a JSON object, and shortens a long result as any message.
- `ToolCallDelta.Assemble` puts the parts of a stream together in the order of their positions, with the first identifier, name and signature of a call, and gives a call without arguments the arguments `{}`.
- The setting `toolCalls` takes `text`, `native` and `auto` from a file and from `MTPR_AGENT_TOOLCALLS`, refuses another value, and defaults to `text`, the form that the comparison kept. `AgentOptions` refuses a form that does not exist.
- The audit log records the purpose of a model call and the cached and the reasoning tokens that a provider reported, and leaves out what nobody said. The estimate of a provider without usage counts the tools and the calls.

## The changes of a task

- A change that a command makes and that Git ignores, such as the output of a build that a model started with `run_command`, is not recorded as a change of the task. A file that Git tracks is recorded whatever the rules of Git say about its name. Git is asked in parts that stay below the limit of a command line, and when it cannot tell, when it cannot be asked or when the run is cancelled, every change is recorded. With a real repository, the review of the task reads the changes after such a command.

## The providers

- **Chat completions** sends the tools as functions, a message of the model with its calls and null instead of an empty text, and a result with its `tool_call_id`, empty when the result has none. A request without tools is the request of before, field for field. It reads the calls of an answer whatever they leave out, `tool_calls` and `function_call` as the finish of a call, the cached and the reasoning tokens, unknown when they are missing, and the parts of the calls of a stream.
- **Messages** sends the tools with their input schema, the calls as `tool_use` blocks, and the results of a reply as the `tool_result` blocks of one user message, with `is_error` for a failure only; arguments that are no object go back as an empty object. It reads the calls of an answer and of a stream, `tool_use` as their finish, and counts the tokens of the cache as prompt tokens.
- **Generate content** sends the declarations with `parametersJsonSchema`, the calls as `functionCall` parts with their identifiers and signatures, and the results of a reply as the `functionResponse` parts of one entry, without an identifier when the call had none. It reads the calls with their signatures, says that the model stopped to call tools, in a complete answer and at the end of a stream, also when the calls came in an earlier event of it, keeps a filter or the token limit that the service reports with calls, counts the thoughts as completion and reasoning tokens, and numbers the calls of a whole stream.

## The provider simulator

- Every protocol reduces the calls and the results of its native form to the text form, reads the tools in the three forms, and refuses a tool that is no object or has no name, a call without its function or its arguments, and a block of a type that it does not read.
- The calls of an answer go back in the form of the protocol, complete and streamed, with identifiers of the exchange; a block that cannot be read stays in the text, and an answer without calls is delivered as it is.
- A responder sees the tools that a request offers, with their schemas and how to answer a call.
- The agent completes a task in the native form of every provider with a responder that answers in the text form, and every provider reads the calls of a recorded answer, complete and streamed.
- A recording knows the form of its run from its requests, also a native run that ended before a result of a call went back, and keeps it through an import and an export; a script has none.

## The evaluation

- Every scenario of the repository passes with its sample in the native form, without a call that cannot be read and without a rejected answer, and the results of its calls are messages of their own.
- A recording of a native run replays in the native form whatever the settings choose, and the recordings of M14 replay in the text protocol, in which they were made.
- The usage counts the calls and the tokens of the reviewer, the cached and the reasoning tokens that the service reported, and the runs that fell back to the text protocol; the report shows the form and the tokens.
