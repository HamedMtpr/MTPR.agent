# M16 — Native Tool Calling: Operations

- [Back to index](index.md)

## Scope

This guide is for whoever runs the agent, the agent service or the evaluation and chooses how the agent calls its tools: in its text protocol, or in the native form of the provider. It also says how a responder answers a run in the native form, what the audit log records about the tokens, and how the comparison of the two forms is run. How the code is built up is described in the [coding guide](../coding/m16_native_tool_calling.md).

## Choosing the form

The setting `toolCalls` of the configuration of M12 chooses the form:

| Value | What the agent does |
|---|---|
| `native` | Sends the tools with every request in the form of the provider, reads the calls of the model as structured calls, and sends every result back bound to its call |
| `text` | Describes the tools in its instructions and reads a call as a fenced block named `tool_call` in the text of a reply, as before M16 |
| `auto` | Starts in the native form, and goes on with the text protocol for the rest of a run whose service refuses the tools of its first request |

```json
{
  "model": "deepseek-v4.1-flash",
  "toolCalls": "native"
}
```

The setting belongs to the configuration, which names the model, so it is chosen for a model; a service that runs another model is given another file. The environment variable `MTPR_AGENT_TOOLCALLS` replaces it, as every setting of M12 can be replaced. Without the setting the agent uses the text protocol, which the [comparison](#the-comparison) kept as the default.

- **The deployment that GapGPT hosts in Iran**, `gapgpt/deepseek-v4.1-flash`, needs `native`: its server takes the calls that the model writes out of an answer to a request without tools, so the text protocol gets nothing from it.
- **A service that refuses tools**, such as a local server whose model cannot call tools, is served by `auto`: the first request is refused with `400` or `422`, the event `NativeToolsRefused` says so, and the run goes on with the text protocol.
- **A server that ignores the tools** of a request without refusing them leaves the model without a way to call a tool. Such a server needs `text`.
- **A responder of M13** answers either form: the simulator delivers the blocks of an answer as calls of the protocol of the provider.

## What the audit log records

The entry `model.called` records with every call:

| Field | Meaning |
|---|---|
| `purpose` | What the call was for: `agent` for the loop, `review` for the independent reviewer |
| `cachedPromptTokens` | The prompt tokens that the service read from its cache, when it reports them |
| `reasoningTokens` | The completion tokens of the reasoning of the model, when the service reports them |

A field that the service does not report is left out: it is unknown, not zero. The prompt tokens include the cached ones, and the completion tokens include the reasoning ones. The cost of a call is calculated with the prices of the configuration and leaves out the discount of the cache.

## A responder in the native form

In the native form the instructions neither describe a call nor list the tools, because the tools come with the request. `show` and `next` of the provider simulator therefore list the tools that a request offers, with their schemas, and say how to answer a call:

```text
The request offers 32 tool(s) in the native form of its protocol. Answer a call as a fenced block named tool_call that holds a JSON object with the "name" of the tool and its "arguments"; the simulator delivers every such block as a call of the protocol.
- read_file: Reads a text file of the workspace. ...
  Arguments schema: {"type":"object",...}
```

The responder writes its answers as before. The simulator shows a call of the model as a block with the identifier of the call, and a result as a `tool_result` element of the role `tool`:

~~~text
[assistant]
```tool_call
{"id":"call_1_1","name":"list_directory","arguments":{"path":"."}}
```

[tool]
<tool_result id="call_1_1">
Succeeded
README.md
src/
</tool_result>
~~~

A recording keeps this text form and the form of its run. The evaluation replays a recording in the form in which it was made, whatever the settings choose; the recordings of M14 replay in the text protocol. A script, which holds answers only, takes the form of the settings.

## Running the evaluation in a form

The form of the runs of the evaluation comes from their settings, so a file given with `--settings` chooses it for every run of a command:

```bash
export GAPGPT_API_KEY=...
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 2 --through-service --settings evaluation/validation/native-comparison/settings-native.json --label "native"
```

`result.json` of every run holds `toolCalls`, the form that its settings chose, and its usage holds `cachedPromptTokens`, `reasoningTokens`, `reviewModelCalls`, `reviewTokens` and `fallbacksToText`. The report shows the form of every run, with `text after a refusal` for a run that fell back, and a table of the tokens: the prompt, the cached, the completion and the reasoning tokens, and the calls and the tokens of the reviewer.

## The comparison

The comparison of the two forms lies in [`evaluation/validation/native-comparison`](../../evaluation/validation/native-comparison/README.md), with its settings, its results and its reports. It ran every scenario twice in each form with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, and the deployment that GapGPT hosts in Iran in the native form.

| | Text | Native | Native, hosted in Iran |
|---|---:|---:|---:|
| Passed | 18 of 18 | 17 of 18 | 17 of 18 |
| Tool calls that could not be read | 17, in 9 runs | 1 | 0 |
| Model calls for a run that passed | 13.8 | 16.4 | 13.4 |
| Cost for a run that passed | 0.0216 USD | 0.0242 USD | 0.0137 USD |

- Neither run that did not pass failed because of its form: the run of the native form showed a defect of the agent, which is fixed, and the run of the deployment hosted in Iran lost its connection.
- The native form could not read one call where the text protocol could not read 17, but the model makes fewer calls in one answer in it, so the same work takes more rounds. With this model the text protocol therefore stays the default.
- The deployment hosted in Iran works in the native form only, and was the cheapest of the three.
