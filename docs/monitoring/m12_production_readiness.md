# M12 — Production Readiness: Monitoring

- [Back to index](index.md)

## Scope

This guide describes what a host of the agent can observe: the execution log while a run works, the report at the end of a run, the measurements that a monitoring system collects, and the audit log that is kept afterwards. The settings behind them are described in the [operations guide](../operations/m12_production_readiness.md), and the design in the [implementation details](../coding/m12_production_readiness.md).

| Source | Answers | Kept |
|--------|---------|------|
| Execution log | What is the agent doing right now? | By the logger of the host |
| Report | What did this run use, and where did its time go? | With the outcome of the run |
| Measurements | How do the runs of this host behave over time? | By the monitoring system of the host |
| Audit log | What exactly did the agent do, and who allowed it? | As a file, for as long as the organization needs it |

The report, the measurements and the audit log exist when the host passes the production options to the agent.

## Execution log

The agent reports every step of a run as an event to the logger of the host: the start and the end of the run, every model call and every tool call. M12 adds four events:

| Event | Meaning | Worth attention when |
|-------|---------|----------------------|
| `PermissionDenied` | A tool call was refused, with the rule or the mode that decided | The same call is refused again and again: the task needs something that the permissions do not give |
| `ModelRetried` | A model call failed for a passing reason and is tried again, with the reason and the wait | It happens in most runs: the provider is overloaded, or a rate limit is too low for the work |
| `LimitReached` | The run used up a limit, with the limit and what was used | It happens often: the limits do not fit the tasks |
| `UsageReported` | The report of the run in one line | — |

D2 adds three events, for the messages of a conversation and for the text beside the tool calls:

| Event | Meaning | Worth attention when |
|-------|---------|----------------------|
| `WorkspaceChanged` | Files changed between two messages of a conversation, and not through the agent. The model is told which | — |
| `ConversationDigested` | The conversation went on with a digest of its earlier messages, with the reason: another service, model or form of the tool calls, or a conversation that is too long to stay in full | It happens with most messages: `maxConversationCharacters` is too low for the answers of the model, or the conversation should start anew |
| `ModelCommented` | What the model wrote beside its tool calls, or an answer that was not accepted as final | — |

The secrets that the host knows are removed from every message before it reaches the logger.

Every event carries the counts of the run up to that moment, `AgentEvent.Counts`: the model calls that were answered, the retries, the tool calls that ended and the tool calls that were denied. A host that shows a run while it works reads them there and does not count the events; the last counts of a run are those of its report. The agent service passes them on as [`counts`](../protocol/agent_service_v1.md#counts).

## Report of a run

The outcome of a run carries a report. The same numbers are written to the execution log in one line and to the audit log.

| Value | Meaning |
|-------|---------|
| Duration | The time since the first model call or tool call of the runner |
| Model calls, retries | The calls that were answered, and how often a failed call was tried again |
| Prompt tokens, completion tokens | What was sent to the models and what they generated |
| Estimated | Whether a provider reported no tokens, so that they were estimated from the length of the text |
| Cost, currency | The price of the tokens, or unknown when a model without a price was called |
| Tool calls, commands | How many tool calls were made, including refused ones, and how many external commands were started |
| Time in the model, in tools, in commands | Where the duration went |
| Per model | Calls, tokens, estimate and cost of every model |
| Per tool | Calls, failures, total time and longest call of every tool |

In one line a report reads:

```text
11 model call(s), 11000 + 2200 tokens, 0.0495 USD; 9 tool call(s), 14 command(s); 46.1 s in total, 0.1 s in the model, 45.8 s in tools.
```

The cost is calculated from the prices that the host configured. It is not an invoice of the provider.

## Measurements

The agent publishes measurements through the metrics of .NET under the meter `MTPR.Agent`. Nothing is sent anywhere by the agent itself: a host collects the meter with the tool of its choice, for example with an exporter of OpenTelemetry that is told to read this meter, or, for a look at the running process of the host, with `dotnet-counters monitor --counters MTPR.Agent`.

| Instrument | Kind | Tags | Meaning |
|------------|------|------|---------|
| `mtpr.agent.runs` | counter | `status` | Runs that ended |
| `mtpr.agent.run.duration` | histogram, seconds | `status` | How long a runner worked until a run ended |
| `mtpr.agent.model.calls` | counter | `model`, `outcome` | Model calls that were `answered` or that `failed` |
| `mtpr.agent.model.duration` | histogram, seconds | `model` | How long a model call took, including the waits between attempts |
| `mtpr.agent.model.tokens` | counter | `model`, `direction` | Tokens that went `input` and came `output` |
| `mtpr.agent.model.cost` | counter | `model`, `currency` | The price of the tokens |
| `mtpr.agent.model.retries` | counter | `model` | Failed model calls that were tried again |
| `mtpr.agent.tool.calls` | counter | `tool`, `status` | Tool calls by the status of their result |
| `mtpr.agent.tool.duration` | histogram, seconds | `tool` | How long a tool call took |
| `mtpr.agent.commands` | counter | `program`, `outcome` | External commands that `succeeded` or `failed` |
| `mtpr.agent.command.duration` | histogram, seconds | `program` | How long a command took |
| `mtpr.agent.permission.decisions` | counter | `decision`, `access` | What the permissions decided about tool calls |

The values of `status` for a run are `Succeeded`, `Failed`, `Cancelled`, `IterationLimitReached` and `ResourceLimitReached`. The values of `status` for a tool call are `Succeeded`, `Failed` and `Denied`.

### What to watch

- **Runs that do not succeed**: the share of runs with another status than `Succeeded`, by status. A rise of `Failed` points to the provider or to the machine; a rise of the two limits points to limits that do not fit the tasks.
- **The provider**: failed model calls, retries and the duration of a model call. Retries cost time before they cost a run.
- **Cost**: the cost counter by model, as a rate over time.
- **Slow steps**: the duration of the build and test tools and of the commands. A build that gets slower uses the time limit of its command and of the run.
- **Refusals**: denied decisions by access. Denied writes or commands in a mode that should allow them point to a rule that is too wide.
- **Failing commands**: commands with the outcome `failed`. A build that fails is ordinary work of the agent; Git that fails is not.

## Audit log

### The files

- The audit log is written by the host into the directory of the setting `audit.directory`. Every start of the host writes one file with the name `audit-<time>-<identifier>.jsonl`, where the time is in UTC.
- The file is a text file in UTF-8 with one entry per line. An entry is on the disk before the agent goes on, and the file can be read while it is being written.
- The agent never changes or deletes a log. The directory must lie outside the workspace.

### An entry

Every line is one JSON object. Shown on several lines here:

```json
{
  "sequence": 14,
  "time": "2026-12-09T10:06:00.2920127Z",
  "run": "67592806fdf54a759d9809596a75a285",
  "kind": "tool.called",
  "data": {
    "call": "call-2-1",
    "tool": "write_file",
    "arguments": "{\"path\":\"src/Greeter.cs\",\"content\":\"// gone\"}",
    "access": "Write",
    "decision": "Deny",
    "reason": "The permission mode 'ReadOnly' decides calls with write access that no rule describes.",
    "status": "Denied",
    "resultCharacters": 197,
    "durationMs": 24
  },
  "previous": "c27341e875d9a9f277ac401e2a26bab66409daf5d1782a0e30d475b3330d3a68",
  "hash": "7022c28dbcd0ab934b578cade3073d77eeb03e3509f806dc267d891698b005e4"
}
```

| Property | Meaning |
|----------|---------|
| `sequence` | The number of the entry in its file, starting with 1 |
| `time` | When it happened, in UTC |
| `run` | The identifier of the runner that the entry belongs to |
| `kind` | What happened |
| `data` | The details, which depend on the kind |
| `previous` | The hash of the entry before; empty for the first entry |
| `hash` | The hash of everything in the line before it |

### Kinds of entries

| Kind | Written when | Details |
|------|--------------|---------|
| `event.<name>` | The agent reports an event of the execution log, such as `event.RunStarted` or `event.ToolStarted` | The iteration and the message |
| `model.called` | A model call was answered | The model, the prompt and completion tokens, whether they are estimated, the cost and the currency, and the duration |
| `model.failed` | A model call failed after its last attempt | The model, the error and the duration |
| `tool.called` | A tool call ended, also a refused one | The call, the tool, the arguments, the access, the decision with its reason, the status of the result, the size of the result and the duration |
| `approval.answered` | An approval request was answered | The action, what was asked, whether the `user` or the `permissions` decided, and the answer |
| `command.executed` | An external command ended or could not be started | The program, the arguments, the working directory, the exit code and the duration |
| `run.completed` | A run ended | The status, the summary, the iterations, the model calls and retries, the tokens, the cost, the tool calls, the commands and the duration |

- The start of every model call and of every tool call is an event, so it is recorded before the call happens.
- A text of more than 2,000 characters is shortened, and the secrets that the host knows are removed from every text.
- The log does not contain the content of files, the requests to the model or the output of commands. What the model writes beside its tool calls is in the entries `event.ModelCommented`, and its answer in `run.completed`.

### Verifying a log

A log is verified by the host, with the verification that the agent provides, or by any program that follows the form above:

- The hash of an entry is SHA-256 over the text of its line up to the property `hash`, as lower-case hexadecimal digits. With a key it is HMAC-SHA-256 with the key of the host.
- Every entry must have the next number and must name the hash of the entry before it.
- The verification returns whether the log is in order, how many entries are, the hash of the last entry that is in order, and for a log that is not in order the first line with a problem and what is wrong with it.

| The verification says | It means |
|-----------------------|----------|
| The entry does not carry the hash of its content | The line was changed, or the log was written with another key than the one that was given |
| The entry has another number than expected | Entries were removed, inserted or reordered |
| The entry does not follow the entry before it | An entry was removed, inserted or replaced |
| The line is not a complete entry | The line was cut off, for example by a crash in the middle of a write, or it is not an entry at all |

- **Use a key.** Without a key, whoever can rewrite the whole file can also rewrite its hashes. The key is read from the environment variable that the setting `audit.keyVariable` names.
- **Keep the last hash.** A log that was cut off at its end still verifies. The host knows the hash of the last entry that it wrote; kept somewhere else, it shows later that the log is complete.
- **A log that is still being written** can be verified. The file is only read.

### When the log cannot be written

The agent does not work without its audit log. When an entry cannot be written, the run starts no further model call, tool call or command and approves nothing any more. It ends as `Failed`, whatever it reached by then, and its outcome names the first entry that is missing and the reason, such as `The entry 'command.executed' could not be written to the audit log: …`. When the entry is missing before the loop of the agent begins, such as the start of the run or a command of the tests before the first change of an engineering task, the host gets this error in place of an outcome.

What a missing entry says about its step depends on its kind. The events that start a model call or a tool call are written before the call, so without them the call did not happen. The other entries are written after their step: a model call that was answered, a command that ended, an approval that was given and a tool call that ended have happened, and only the outcome of the run says so. Look at the workspace before the task goes on.

The entry is not written later either, neither with the next entry nor when the log is closed, so the log never names a step at another place than the one where it happened. When a part of the entry reached the disk, the next entry takes its place, and when none follows, the closing of the log takes the part away. Only a disk that refuses this as well keeps it: the verification then says that the last line is not a complete entry, and every entry before it still counts.

A log that is closed without an entry leaves no file. This is what is left of a run that was refused before it started, for example because of its settings.
