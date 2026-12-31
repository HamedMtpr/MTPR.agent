# Agent service protocol, version 1

- [Back to index](index.md)

The agent service runs the agent in a process of its own, on the machine that has the repository, the .NET SDK and Git. A client drives it over this protocol: it opens a session on a workspace, starts a task, follows the events of the run, answers its requests for approval, stops it and reads how it ended. The desktop application, a UI in the browser and the console client are clients; none of them contains the agent. This document is for whoever writes a client. Whoever runs the service finds its options in the [operations guide](../operations/m15_agent_service.md).

## Version

The protocol has the version `1`. Its paths start with `/v1/`, and the handshake and `GET /v1/service` name the version in the field `protocol`.

Within a version the service may add paths, methods of a path, fields of a message and types of an event. A client ignores a field and an event type that it does not know. A change that a client of the version would misread, such as a field that is removed, renamed or given another meaning, comes with a new version and new paths, and the service names the version that it speaks.

## Transport

- HTTP/1.1 on the loopback address `127.0.0.1`, on a port that the service chooses at its start unless it is told one. The service does not listen on any other address, so another machine cannot reach it.
- Commands are requests with JSON bodies in UTF-8. The events of a session are [Server-Sent Events](https://html.spec.whatwg.org/multipage/server-sent-events.html).
- There is no encryption: the traffic does not leave the machine. Access from another machine needs encryption and credentials and is not part of version 1.

## Handshake

The service creates a secret of 32 random bytes at its start. It writes the handshake as the first line of its standard output, for the client that started it:

```json
{"protocol":1,"address":"http://127.0.0.1:51234/","secret":"q9W2h0yXxP6iCq1J4m2dX9-4hHqX0p8vXo3w0kz7r_U"}
```

It also leaves the handshake in an endpoint file, for a client that did not start it: by default `endpoint.json` in the directory `MTPR.Agent/Service` of the application data of the user (`%LOCALAPPDATA%` on Windows, `~/.local/share` on Linux, `~/Library/Application Support` on macOS). On Linux and macOS only the owner can read the file; on Windows it lies in the profile of the user, which other users cannot read. The service removes the file as the first step of its stop, before it closes its sessions, so a client does not find a service that is about to end. It leaves the file when another service has written its own handshake into it meanwhile.

A client reads the handshake with `ServiceHandshake.Parse`, or with `EndpointFile.Read`. A handshake of another version, or one without a secret, is refused. A secret is valid for one start of the service.

### Starting a service

A client can use a service that runs, and start one when none runs. Two clients that look at the same moment would both find no service and both start one, so such a client takes a turn before it reads the endpoint file. The turn is the file `<endpoint file>.lock`, for example `endpoint.json.lock`, which one process at a time holds open for itself alone: opened without sharing on Windows, and with an exclusive `flock` on Linux and macOS. The client gives the turn back when it found a service, or when the service that it started has left its handshake; the next client then finds that service. The system frees the file when the client ends, however it ended, and the file itself stays. `EndpointFile.TakeTurnAsync` takes a turn. A client that only looks for a service, as the console client does, needs none.

One service works with a data directory at a time. It holds the file `service.lock` in the directory until it stopped. A second service with the same directory waits up to 20 seconds for one that is stopping. Then it ends with the exit code `1`, without a handshake, and says why on its error output.

## Access

Every request needs the secret, and the service refuses what does not come from a program of the user:

| Request | Answer |
|---|---|
| without `Authorization: Bearer <secret>`, or with another secret | `401` |
| from another address than the loopback address | `403` |
| under another host name than `127.0.0.1` or `localhost` | `403` |
| with an `Origin` header of another site than the service itself | `403` |

The host name and the origin keep a web page from calling the service: a page that the user visits can send requests to the local machine, but it names its own site in `Origin`, or it reaches the service under a host name of its own. The service compares the secret in constant time.

A client names itself in the header `X-MTPR-Client`, such as `console` or `desktop`: 1 to 64 letters, digits, dots, hyphens and underscores, starting with a letter or a digit. A client without a name is recorded as `client`, and an invalid name is answered with `400`. The audit log of a run records the client that started the run and the client that answered each request for approval. Anyone who holds the secret is the user; the name tells the clients of the user apart and is not a credential.

A page in a browser cannot set the header `Authorization` with the `EventSource` of the browser. A browser client reads the events with `fetch` and a readable stream instead. Version 1 serves no page, so a UI in the browser is a page that the service will serve under its own origin.

## Messages

- Names are in camel case, and so are the values of an enumeration: `succeeded`, `resourceLimitReached`, `bugFix`, `toolCompleted`.
- A message without a value that it needs, or with `null` where it needs a value, is answered with `400`. A field that a message does not need may be left out.
- Times are ISO 8601 with their offset, such as `2026-12-16T18:42:06.1234567+00:00`.
- A path is a full path on the machine of the service. The service and its client can have different current directories, so a relative path is refused. So is a path that no file can have, such as one with the character NUL.
- A refusal has the body `{"error":"<what is wrong, in words for the user>"}`.

| Status | Meaning |
|---|---|
| `400` | The request cannot be understood, or the agent cannot do it: a body that cannot be read, a path that is not full or that no file can have, a workspace that does not exist or whose link leads nowhere, a task that the agent refuses, settings that the agent refuses, a provider that the agent does not have, an address, a key or a variable that the service cannot use, a provider choice or changes of the settings that it cannot write to its data directory, changes of the settings that it cannot read there, an audit log that cannot be opened or written when a run starts |
| `401` | The request lacks the secret |
| `403` | The request does not come from a program of the user |
| `404` | The path does not exist, or names a provider, a session, a run or a request for approval that does not exist |
| `405` | The path does not take requests of this method |
| `409` | The request conflicts with the state: a workspace that has a session already or whose session is still being closed, a session that runs a task already, a session that is closed, a service that stops, a request for approval that was decided |

## Commands

| Method and path | Body | Answer |
|---|---|---|
| `GET /v1/service` | | `200` with [service](#service) |
| `POST /v1/service/stop` | | `202`; the service closes its sessions and stops |
| `GET /v1/service/providers` | | `200` with a list of [providers](#providers) |
| `PUT /v1/service/provider` | [provider choice](#provider-choice) | `200` with [service](#service); `400` when the service cannot use or write the choice, which then changes nothing |
| `PUT /v1/service/providers/{provider}/key` | [key](#key-of-a-provider) | `200` with [service](#service); `400` when the service cannot use the key or the variable, or cannot write the name of the variable, which then changes nothing; `404` |
| `POST /v1/service/check` | | `200` with a [check](#check) of the connection to the provider |
| `GET /v1/settings` | | `200` with [settings](#settings); `400` when the service cannot read the changes |
| `PUT /v1/settings` | the changes, as a configuration file | `200` with [settings](#settings); `400` when the agent would refuse them, or the service cannot write them |
| `PATCH /v1/settings` | the settings to change among the changes, as a configuration file | `200` with [settings](#settings); `400` as for `PUT`, and when the service cannot read the changes before |
| `GET /v1/sessions` | | `200` with a list of [sessions](#session) |
| `POST /v1/sessions` | [open session](#open-session) | `201` with the [session](#session) and its `Location`; `200` with the session that is open on the workspace, when the request joins it; `400`; `409` when the workspace has a session that the request does not join, or its session is still being closed |
| `GET /v1/workspace?path=<path>` | | `200` with the session of the [workspace](#workspace), when it has one; `400` for a path that is not full or that no file can have |
| `GET /v1/sessions/{session}` | | `200` with the [session](#session); `404` |
| `DELETE /v1/sessions/{session}` | | `204` once the run that worked has ended as cancelled; `404` |
| `POST /v1/sessions/{session}/release` | | `200` with `{"closed":true}` when nobody used the session, which is closed then, or with `{"closed":false}` when it [stays open](#release-of-a-session); `404` |
| `GET /v1/sessions/{session}/settings` | | `200` with the [settings](#settings-of-a-session) of the session; `404` |
| `PUT /v1/sessions/{session}/settings` | the changes of the session, as a configuration file | `200` with the [settings](#settings-of-a-session) of the session; `400` when the agent would refuse them, or when a session cannot have them of its own; `404` |
| `PATCH /v1/sessions/{session}/settings` | the settings to change among those of the session, as a configuration file | `200` with the [settings](#settings-of-a-session) of the session; `400` as for `PUT`; `404` |
| `GET /v1/sessions/{session}/events` | | `200` with the [events](#events); `404` |
| `POST /v1/sessions/{session}/runs` | [task](#task) | `201` with the [run](#run) and its `Location`; `400`; `409` when a run works |
| `GET /v1/sessions/{session}/runs/{run}` | | `200` with the [run](#run); `404` |
| `POST /v1/sessions/{session}/runs/{run}/stop` | | `202` with the [run](#run); it ends as cancelled at the next step of the agent |
| `POST /v1/sessions/{session}/runs/{run}/approvals/{approval}` | [answer](#answer) | `200` with `{"outcome":"accepted"}`; `404`; `409` when it was decided |

Names in a path are escaped as the parts of a URL are.

### Service

```json
{
  "protocol": 1,
  "agent": "1.0.0.0",
  "provider": "gapgpt",
  "address": "https://api.gapgpt.app/v1/",
  "keySet": true,
  "keyVariable": "GAPGPT_API_KEY",
  "keyRevision": "0f8b1c52-6f1e-4a7d-9a54-3c1d2e7b90aa",
  "model": "deepseek-v4.1-flash",
  "approvalTimeoutSeconds": 600,
  "sessions": 1
}
```

`provider` and `address` name the provider that the runs call from now on; a [provider choice](#provider-choice) changes them. `keySet` says whether the service has a key for the provider; the key itself is never shown. `keyVariable` names the environment variable of the service that holds the key when a client named one, and is `null` otherwise. `model` is the model of the settings in effect, and `null` when the settings cannot be used. `approvalTimeoutSeconds` is `null` when a request for approval waits until its run stops.

`keyRevision` tells the key of the provider from the keys before and after it, and is `null` when the service has none. A key in the place of another one looks the same in every other field, so the service gives every key a revision of its own, also a key that is set again after it was removed. A key that is sent again while the service has it keeps its revision, and so does a key when something else changes. The service chooses the revision at random, so it says nothing about the key, and writes it nowhere: after its next start the same key has another one. A client only compares the revision with the one that it read before. A service of an earlier version leaves the field out, and a client cannot know then whether a key is still the one that it was.

### Providers

```json
[
  { "name": "gapgpt", "address": "https://api.gapgpt.app/v1/", "needsKey": true },
  { "name": "local", "address": "http://localhost:11434/v1/", "needsKey": false }
]
```

The providers that the service can call: `gapgpt`, `openai`, `openai-compatible`, `local`, `anthropic` and `google`. `address` is the address of the service of the provider as the provider names it, which a choice without an address uses. `needsKey` is `false` for a server on the machine of the user.

### Provider choice

```json
{ "provider": "local", "address": "http://127.0.0.1:11434/v1", "key": null, "keyVariable": null }
```

The provider that the runs call from now on; a run that works keeps the provider that it started with. Only `provider` is needed.

| Field | Meaning |
|---|---|
| `provider` | The name of one of the [providers](#providers) |
| `address` | The address of the service of the provider, of a local server, or of the provider simulator that stands in for them, on HTTP or HTTPS, with or without the slash at its end. Without it, the address of the provider itself |
| `key` | The key of the provider. The service holds it in its memory until it stops, shows it in no answer and writes it to no file. An empty key removes the key of the provider. A key has at least 8 characters of ASCII without spaces, so that the agent can keep it out of what it sends to the model and out of what it records |
| `keyVariable` | The environment variable of the service that holds the key, in place of the key itself. Its value has at least 8 characters, and its name contains a word such as `KEY`, `TOKEN` or `SECRET`, as for the option `--key-variable` of the service |

A choice names `key` or `keyVariable`, not both. With neither, the key of the provider stays what it is: the service keeps the key of every provider that it was given until it stops, so a client that changes only the address sends no key again, and the key of one provider is never sent to another one.

The service keeps the provider, the address and the name of the variable in `provider.json` of its data directory, and never a key. A service that is started without `--provider`, `--address` and `--key-variable` calls the provider of that file, and `gapgpt` when no client chose one; a service that is started with one of the three calls what its options say. A variable that holds no key any more at the next start leaves the provider without a key: `keySet` is `false`, and `keyVariable` still names it.

### Key of a provider

```json
{ "key": null, "keyVariable": "GAPGPT_API_KEY" }
```

The key of the provider that the path names, which need not be the one that the runs call. A request names `key` or `keyVariable`, not both, with the meaning that they have in a [provider choice](#provider-choice), so an empty key removes the key of the provider. With neither, the request would change nothing, and is answered with `400`.

The provider that the runs call and its address stay what they are, also when another client chose them a moment before. A provider choice names them as well, so a client that sent one for the sake of the key alone would put back what it had read before. A client therefore sends a provider choice when the user chose a provider or an address, and this request when the user only entered a key or removed it.

A key belongs to its provider, and the service sends it to the address that the provider has when a run starts. The answer describes the provider that the runs call, so it does not say whether another one has a key. The name of a variable is kept in `provider.json` only for the provider that the runs call, together with the provider and its address. For another provider the service holds the key that the variable has at this moment, until it stops.

### Check

```json
{
  "succeeded": false,
  "provider": "gapgpt",
  "address": "https://api.gapgpt.app/v1/",
  "model": "deepseek-v4.1-flash",
  "keySet": true,
  "keyRevision": "0f8b1c52-6f1e-4a7d-9a54-3c1d2e7b90aa",
  "seconds": 0.412,
  "finding": "The service of the provider refused the key. GapGPT request failed with status 401: Incorrect API key provided."
}
```

The service sends one short request to the model of the settings, with the provider, the address and the key that a run would use, and with a limit of 16 tokens for the answer. A provider that charges for its answers charges for this one as well. A check that fails is a finding and no refusal: the answer is `200`, `succeeded` is `false`, and `finding` says in words for the user what came back, without a key that the service of the provider repeated, also when a client replaced or removed this key meanwhile. The findings tell apart a model that answered, a key that was refused or is missing (`401` and `403`), an address or a model that the service of the provider does not know (`404`), another refusal, a service that cannot be reached, an answer that is not the answer of the provider, and no answer within 30 seconds. When the settings cannot be used, nothing is sent, `model` is `null`, and `finding` says why.

`provider`, `address`, `model`, `keySet` and `keyRevision` name what the request carried, with the meaning that they have in the [service](#service). A client can change the settings, or replace the key, before the answer comes, and a check says nothing about what the service has by then. A client that keeps the finding on the screen therefore compares these fields with those of `GET /v1/service`, and takes the finding away as soon as they differ.

A provider simulator that replays a recording gives the check the next recorded answer, as it gives every request. A recorded run is therefore started without a check before it.

### Settings

The settings of the runs are configuration files of M12. A run reads them when it starts, in this order: the defaults of the service, which keep the audit logs in its data directory; the files that the service was started with; and the changes of the clients. A later file replaces single settings of an earlier one.

```json
{
  "files": ["/home/dev/agent.json"],
  "changes": { "maxIterations": 30 },
  "effective": { "audit": { "directory": "/home/dev/.local/share/MTPR.Agent/Service/audit" }, "model": "deepseek-v4.1-flash", "maxIterations": 30 },
  "problem": null
}
```

`effective` is `null` and `problem` says why when the settings cannot be used; no run starts then. No run starts either when the settings limit the cost and nobody gave the price of the model: `problem` says so beside the settings in effect, and every other setting can still be changed. The service keeps the changes in its data directory, so they outlive the service. Secrets are no settings: the key of the provider belongs to the [provider choice](#provider-choice), and the service never writes it to a file.

All clients share the changes. A client changes them in one of two ways, and the body of both is an object in the form of a configuration file:

- **`PATCH /v1/settings` changes single settings.** What the body does not name stays as it is, also when another client changed it a moment before: the service applies the changes of its clients one after the other. A section is changed setting by setting, a single value and a list are replaced as a whole, and `null` takes a change back, so that the files decide about the setting again. This is the form of a [JSON Merge Patch](https://www.rfc-editor.org/rfc/rfc7396). A client that lets the user change settings sends what the user changed, and nothing else.
- **`PUT /v1/settings` replaces the changes as a whole**, and `{}` removes every change. Nothing is left of what other clients changed.

This body sets a limit, takes the change of `maxIterations` back and leaves every other change as it is:

```json
{ "maxIterations": null, "limits": { "maxToolCalls": 200 } }
```

Changes that are refused change nothing. The names of settings are read as in a file: the case of their letters counts, and a name that comes twice in a section is answered with `400`. When somebody damaged the file with the changes, a `PATCH` is refused and leaves the file as it is, so that nothing in it is lost without a word, and a `PUT` replaces it.

The [provider choice](#provider-choice) and the settings are changed with requests of their own, and no transaction joins them. A client that changes both can end with the first change made and the second one refused, so it tells its user which of them the service confirmed.

### Settings of a session

A session has the settings of the service. A client can give it a permission mode and limits of its own, which replace those of the service for its runs and for no other session:

```json
{ "permissions": { "mode": "automatic" }, "limits": { "maxCost": 0.5, "maxDurationSeconds": 900 } }
```

`PATCH` changes single settings among those of the session, and `PUT` replaces them as a whole, in the way in which the two change the [settings of the service](#settings). After a `null` in a `PATCH`, or without the setting in a `PUT`, the setting of the service holds again. The answer has the form of the [settings](#settings): `files` are those of the service, `changes` are those of the session, and `effective` is what the next run of the session works with. Only `permissions.mode` and `limits` can be given; anything else, such as another model or a rule, belongs to the settings of the service and is answered with `400`. The changes last as long as the session and are written to no file. The audit log of a run records them with its start.

| Mode | What the agent does |
|---|---|
| `default` | It reads, and asks before every change and every command, a build and the tests among them. A client can call this way of approving *manual* |
| `automatic` | It does what is safe: it also creates and edits files, builds and runs tests. It asks before what is risky: to delete or move a file, to change the version of a package, to change the repository with Git, or to run a command |
| `acceptEdits` | It changes files without asking, also when it deletes or moves them, and asks before every command, a build and the tests among them |
| `readOnly` | It reads, and changes and runs nothing |
| `autonomous` | It asks for nothing |

The rules of the settings apply in every mode, and the [operations guide of M12](../operations/m12_production_readiness.md) describes the modes and the limits in full. A limit counts for one run, and the answer to a message is one run. A limit of the cost needs the price of the model in the settings of the service; without it a change that sets such a limit is answered with `400`. When the price is gone after the limit was set, for instance because another model was chosen, `problem` names it, and every other change is taken as before.

### Open session

```json
{
  "workspace": "/home/dev/repo",
  "knowledge": { "directories": ["/home/dev/docs"], "memoryFile": "/home/dev/state/memory.json" },
  "checkpoints": "/home/dev/state/tasks",
  "join": true
}
```

A [workspace](#workspace) has one session at a time. Without `knowledge` the runs have no knowledge tools, and without `checkpoints` the session runs no engineering tasks.

With `join` the service answers with the session that is open on the workspace, with `200` and without a `Location`, and it opens one with `201` only when the workspace has none. Both are one step: of two clients that ask at the same moment, one opens the session and the other one joins it. A session that is joined keeps the knowledge and the checkpoints with which it was opened, and those of the request do not count.

Without `join`, a workspace that has a session is answered with `409`, so no client gets a conversation that it did not ask for. A service that does not know the field answers in the same way.

### Workspace

```json
{ "session": { "id": "session-1", "workspace": "/home/dev/repo", "activeRun": null, "lastSequence": 41, "runs": [ ... ] } }
```

`session` is the [session](#session) that is open on the directory of the path, and `null` when there is none, also when the path leads to no directory. A session whose directory went away since it was opened is still found by the path with which it was opened, so that a client can close it. The path is escaped as a value in a URL is: `GET /v1/workspace?path=%2Fhome%2Fdev%2Frepo`.

A directory has many paths, and each of them leads to its one session: with a separator at the end, with `.` and `..`, through a link, and in any case of its letters where the file system does not tell them apart. Where the file system does, two paths that differ only in the case of a letter are two workspaces, each with a session, a conversation, a permission mode and limits of its own. Which of the two holds is a property of the directory and not of the operating system: Linux usually tells the cases apart, macOS and Windows usually do not, and each of them has directories that differ. So a client compares no paths. It asks the service, with `join` or with this request.

A link leads to the directory that it names at the moment of the request; when it got another target since a session was opened through it, only the link leads to that session, and the path of the new target does not. A directory that is reached through two mounts counts as two: a drive letter for a directory of the network or of another drive, a share of the machine itself, and a mount that shows a directory once more. So does a directory to which a link on a share of Windows leads outside of the share.

### Session

```json
{ "id": "session-1", "workspace": "/home/dev/repo", "activeRun": "run-2", "lastSequence": 41, "runs": [ ... ] }
```

`workspace` is the full path as it was written when the session was opened, and not always the one by which a client asked for it. `runs` holds every [run](#run) of the session, the first one first, and `activeRun` names the one of them that works; it is `null` when none does. `lastSequence` is the number of its last event.

Runs can start, ask and end while the service describes their session. It reads `lastSequence` first and the runs after it, so `activeRun` and `runs` know at least what the [events](#events) up to this number tell, and can know more. For a client that gets the session and then reads its events, the events up to `lastSequence` are history: a run that started there works only when `activeRun` names it, and a request for approval that came there and is in no `pendingApprovals` was decided.

### Release of a session

```json
{ "closed": false }
```

A client that opened a session and does not need it any more gives it up with `POST /v1/sessions/{session}/release`. The service closes the session only when nobody used it, so that nothing of another client gets lost:

| The session | What the service does | `closed` |
|---|---|---|
| No run was started in it, and it has no [settings of its own](#settings-of-a-session) | It closes the session, and the workspace is free | `true` |
| A run works in it, whichever client started it | The run goes on, and the session stays open | `false` |
| Its runs ended | The session stays open with its conversation, for the next message | `false` |
| A client gave it a permission mode or limits of its own | The session stays open with them, also when no run was started | `false` |

The service decides this in one step with the closing. A run that another client starts at the same moment, or a change of the settings of the session, either comes first, and the session stays open, or it comes later and is refused with `409` or `404`. A client that reads the session first and closes it with a second request does not have this certainty: a run that starts between the two would be stopped.

`DELETE` closes a session whoever uses it, and stops its run. It is for a user who asks for exactly that, as with the command `close` of the console client. A service of an earlier version does not know the release and answers it with `404`. It closes nothing then, and the session stays open until somebody closes it or the service stops.

### Task

| Kind | Body |
|---|---|
| Message | `{"kind":"message","text":"Add a test for the parser."}` |
| Coding task | `{"kind":"coding","text":"Add a test for the parser."}` |
| Engineering task | `{"kind":"engineering","text":"Fix the rounding.","engineeringKind":"bugFix","target":"src/Shop/Shop.csproj","identifier":"rounding"}` |
| Continuation | `{"kind":"continuation","identifier":"rounding"}` |

An engineering task without `engineeringKind` is of the kind `general`; the kinds are those of M11: `general`, `feature`, `refactoring`, `bugFix`, `regressionFix`, `testGeneration`, `migration` and `dependencyUpgrade`. Without `target` the agent finds the project, and without `identifier` the task gets a new one.

The messages of a session form a conversation: the agent answers each one with what the messages before it left. The other tasks know nothing of the conversation, and it knows nothing of them.

- **Its beginning.** The first message of a session starts a conversation. A later one goes on with it, unless it has `"newConversation": true`: then it starts another, and the one before is not continued any more. A conversation lasts as long as its session.
- **What the model gets.** Every earlier message and every answer in full, also when the run of a message failed or was stopped, and the last message with all its steps. The results of tools of older messages are shortened, and so is the conversation when it grows beyond `maxConversationCharacters` of the settings, 100,000 characters unless they say otherwise.
- **A digest.** When the provider, its address, the model or the form of its tool calls changed since the last message, the earlier steps are not sent to the new one. It gets a digest of the conversation: the messages and the answers, a long one shortened, and the names of the changed files. The same happens when what stays in full takes more than three quarters of the limit. The event `conversationDigested` says why.
- **The end of a message.** A message that changed no file ends with the answer of the model, so a question needs no build and no tests. A message that changed files ends like a coding task: once the solution was built, its tests passed and the change was reviewed.
- **Changes of the user.** The user can change files between two messages. The agent names these files to the model with the next message, and the event `workspaceChanged` names them to the client.

### Run

```json
{
  "id": "run-2",
  "session": "session-1",
  "task": { "kind": "message", "text": "Add a test for the parser.", "engineeringKind": "general", "target": "", "identifier": "", "conversation": 1, "message": 2 },
  "client": "console",
  "startedAt": "2026-12-16T18:42:06.1234567+00:00",
  "state": "running",
  "result": null,
  "pendingApprovals": [ ... ]
}
```

`conversation` and `message` are the place of a message in its session: the conversation, from 1, and the message in it, from 1. A task that is no message has neither.

`state` is `running` or `ended`. `result` holds how the run ended:

```json
{
  "status": "succeeded",
  "summary": "The parser has a test for an empty line.",
  "iterations": 6,
  "usage": {
    "durationSeconds": 42.1, "modelSeconds": 30.5, "toolSeconds": 9.8, "commandSeconds": 8.9,
    "modelCalls": 7, "modelRetries": 0, "promptTokens": 61234, "completionTokens": 1890, "tokensEstimated": false,
    "cost": 0.0123, "currency": "USD", "toolCalls": 9, "commands": 2
  },
  "changedFiles": ["tests/Shop.Tests/ParserTests.cs"]
}
```

The status is `succeeded`, `failed`, `cancelled`, `iterationLimitReached` or `resourceLimitReached`. `summary` is the final answer of the agent, or says why the run ended without one. When a call of the model failed, the reason holds what the service of the provider said about it, without the key of the request. `usage` is `null` when the run ended before the agent reported anything, and `cost` is `null` when the settings give no price for the model. `changedFiles` belongs to a message: the files that its answer changed, relative to the workspace, also when the run failed or was stopped. Every file is named once, by the path that the file system keeps, and two files whose paths differ only in the case of a letter are two entries. It is empty when the message changed nothing, and an entry without a name stands for a change whose place the agent does not know, such as one of a command. A task that is no message has no `changedFiles`.

### Answer

```json
{ "approved": true }
```

## Events

`GET /v1/sessions/{session}/events` answers with `text/event-stream`. Every event of a session has a number, from 1 and without a gap, and the session keeps every event while it is open:

```text
id: 7
event: approval.requested
data: {"sequence":7,"type":"approval.requested","time":"2026-12-16T18:42:09.5+00:00","run":"run-2","approval":{"id":"run-2-approval-1","run":"run-2","action":"run_command","details":"Run 'git stash'.","requestedAt":"2026-12-16T18:42:09.5+00:00","expiresAt":"2026-12-16T18:52:09.5+00:00"}}

```

Every event has `sequence`, `type`, `time` and `run`; the other fields belong to its type and are left out otherwise.

| Type | Fields | Meaning |
|---|---|---|
| `run.started` | `task`, `client` | A client started a run |
| `agent` | `kind`, `iteration`, `message`, `counts`, `call` | The agent reported what it does, such as `modelRequested`, `toolCompleted`, `permissionDenied` or `usageReported`, with what the run [counted](#counts) so far, and with the [tool call](#tool-calls) that it is about |
| `approval.requested` | `approval` | The run waits for the approval of the user |
| `approval.answered` | `approvalId`, `approved`, `client` | A client answered a request |
| `approval.expired` | `approvalId` | Nobody answered in time; the request counts as denied |
| `run.ended` | `result` | The run ended |

The events come after a number: the query `?after=<number>`, or the header `Last-Event-ID` that the standard of the events provides. When both are given, the larger counts; without either, every event of the session comes. Then each event comes as it happens.

- **Reconnection.** A client that lost its connection connects again with the number of the last event that it has, and gets every event after it. A session lives in the service, not in a client, so a client that was closed finds its run again, with what it missed.
- **The whole session.** A client that opens a session in the middle of its work reads the events from the first one on, and has the conversation with every step of the agent. This can take a while, and until then the [session](#session) says which run works and which requests wait. The events of earlier runs change nothing of that.
- **The end.** The events end when the session is closed: after the `run.ended` of the run that worked in it. A client that connects again then gets `404`, which says that the session is gone. When the service stops, it closes its sessions before it ends the connections, so the clients get the end of their runs.

A client shows the message of an event of any kind. These kinds tell a client that shows a conversation more:

| Kind | Meaning |
|---|---|
| `toolStarted`, `toolCompleted` | A tool call started, or ended. `call` describes it |
| `permissionDenied` | A tool call was not allowed. `call` names it, and its `toolCompleted` follows |
| `modelCommented` | The model wrote a text that is not the answer of the run: beside its tool calls, or as an answer that the agent did not accept yet. `message` is this text |
| `workspaceChanged` | The user changed files since the last message. `message` names them |
| `conversationDigested` | The model got a digest of the earlier messages, and `message` says why |
| `conversationCompacted` | The results of earlier tool calls were shortened to keep the conversation within its limit |

### Tool calls

```json
{
  "id": "call-3-1",
  "tool": "edit_file",
  "arguments": { "path": "src/Shop/Cart.cs", "edits": [ { "old_text": "return 1;", "new_text": "return 2;" } ] },
  "status": "succeeded",
  "result": "Applied 1 edit(s) to 'src/Shop/Cart.cs'.",
  "changes": [
    {
      "path": "src/Shop/Cart.cs", "type": "modified", "addedLines": 1, "deletedLines": 1,
      "difference": "@@ -12,3 +12,3 @@\n     {\n-        return 1;\n+        return 2;\n     }"
    }
  ],
  "furtherChanges": 0,
  "diagnostics": []
}
```

`call` describes a call twice: `toolStarted` says what the agent asked for, and `toolCompleted` says it again with what came of it. The two have the same `id`, which is unique in its run. The time between the two events is the time that the call took.

| Field | Meaning |
|---|---|
| `id` | The identifier of the call in its run |
| `parent` | The call that runs this one as one of its steps, as `verify_change` does with a build, the tests and a review. Any other call has none |
| `tool`, `arguments` | What the agent asked for |
| `status` | `succeeded`, `failed` or `denied`. A call that runs has none |
| `result` | What the model was told. A call that runs has none |
| `changes` | The changes that the call made to files, as far as they are known: `path`, `type` (`added`, `modified`, `deleted`, `renamed` or `copied`), the numbers of lines, `difference` and, for a file that moved, `oldPath` |
| `furtherChanges` | The number of changes that `changes` leaves out |
| `diagnostics` | The messages of the compiler, the errors first: `file`, `line` and `column` (0 when there is none), `severity` (`error` or `warning`), `code` and `message` |
| `tests` | What the tests came to: `executed`, `failed`, `skipped` and `failures` with the `name` and the `message` of each failed test. A call that ran no tests has none |

`difference` holds the hunks of the unified difference between the file before and after the change. A line that starts with `\` is a remark, such as `\ No newline at end of file`. The difference is empty when the content of the file stayed the same, and `null` when it cannot be shown: the file is no text or too large, or the agent knows only its path.

Secrets are removed from a call as they are from the messages. What is too long is cut and says so: a text of the arguments after 500 characters, the result after 10,000, the differences of a call after 20,000 together, and `changes` after 200 files. A client that needs a whole file reads it in the workspace.

A character that a screen does not show, or that changes the order of the characters around it, is written as its number, such as `<U+202E>`, in the arguments, the paths and the differences of a call and in the details of an [approval](#approvals). With such characters a command or a line of code could look like another one than it is. The joiners and direction marks that Persian and Arabic text needs stay as they are.

### Counts

```json
{ "modelCalls": 3, "modelRetries": 0, "toolCalls": 4, "deniedCalls": 1 }
```

`counts` holds what the run counted up to the event. At the end of the run the first three are the numbers of its `usage`:

| Field | What counts |
|---|---|
| `modelCalls` | The calls of the model that were answered, with the calls that a review of the change made |
| `modelRetries` | The calls of the model that were repeated after a failure |
| `toolCalls` | The calls of tools that ended, with the denied ones. The steps of `verify_change` count, and its own call does not |
| `deniedCalls` | The calls of tools that the permissions, a client that was asked, or a policy did not let through |

A client that shows a run while it works shows these numbers. The events alone do not tell what counts: the call of `verify_change` has events of its own beside those of its steps, and a call of the model for a review has none. `counts` is left out when the event comes from a part of the agent that nobody counts, such as the knowledge of the workspace; the counts did not change then.

## Approvals

A request for approval becomes the event `approval.requested`, and the run waits. Any client that holds the secret may answer; the first answer decides, and a later one gets `409`. A request that nobody answers within `approvalTimeoutSeconds`, ten minutes unless the service was started otherwise, counts as denied: the event `approval.expired` says so, and the audit log records it. A request of a run that was stopped takes no answer any more.

The run asks for one approval at a time, because it waits for the answer before it goes on. `pendingApprovals` of the run lists what waits.

```json
{
  "id": "run-2-approval-1", "run": "run-2",
  "action": "edit_file", "details": "Apply 1 edit(s) to 'src/Shop/Cart.cs'.",
  "requestedAt": "2026-12-16T18:42:09.5+00:00", "expiresAt": "2026-12-16T18:52:09.5+00:00",
  "changes": [ { "path": "src/Shop/Cart.cs", "type": "modified", "addedLines": 1, "deletedLines": 1, "difference": "..." } ]
}
```

`changes` holds the changes that the run makes once the request is approved, in the form of the changes of a [tool call](#tool-calls), with up to 200,000 characters of differences. It is empty when the action changes no file, or when its changes are not known before, as for a command; `details` says what the run wants to do in every case. An approval holds for exactly these changes: when a file changed while the request waited, the agent writes nothing and tells the model to read the file again. A client shows the changes before it takes the answer of the user, and when a difference ends with a remark that lines are not shown, it shows that as well.

## Runs

- A session runs one task at a time. A run that works makes another start `409`.
- A run reads the settings when it starts, those of the service and those of its session, so a change of the settings takes effect with the next run.
- Requests that are on their way at the same time reach the service in any order. A client that changes the settings and then starts a run waits for the answer to the change first, and starts no run when the change was refused: the run could otherwise work with the settings of before, such as a permission mode that the user took back.
- `POST .../stop` asks the run to stop; it ends as cancelled at the next step of the agent. Stopping a run that ended changes nothing.
- Closing a session with `DELETE` stops its run and waits for its end. A [release](#release-of-a-session) stops no run: a session in which one works stays open.
- A session that is closed takes no run and no change of its settings. Such a request is answered with `404`, and with `409` when the session was closed while the request was on its way.

## A session with curl

```bash
MTPR.Agent.Service --settings ~/agent.json --endpoint-file ~/mtpr-endpoint.json &
ADDRESS=$(jq -r .address ~/mtpr-endpoint.json)
SECRET=$(jq -r .secret ~/mtpr-endpoint.json)
AUTH="Authorization: Bearer $SECRET"

curl -s -H "$AUTH" "${ADDRESS}v1/service"
curl -s -H "$AUTH" -H "Content-Type: application/json" -d '{"workspace":"/home/dev/repo"}' "${ADDRESS}v1/sessions"
curl -s -H "$AUTH" -H "X-MTPR-Client: curl" -H "Content-Type: application/json" -d '{"kind":"message","text":"What does the parser do?"}' "${ADDRESS}v1/sessions/session-1/runs"
curl -N -H "$AUTH" "${ADDRESS}v1/sessions/session-1/events"
curl -s -H "$AUTH" -H "Content-Type: application/json" -d '{"approved":true}' "${ADDRESS}v1/sessions/session-1/runs/run-1/approvals/run-1-approval-1"
```

## The .NET client library

`MTPR.Agent.Client` holds the messages of the protocol and `AgentServiceClient`, which sends the commands and follows the events. It reconnects by itself: a connection that breaks is made again with the number of the last event, up to `ReconnectAttempts` times in a row with `ReconnectDelay` between them, and the events end when the session is gone.

```csharp
var handshake = EndpointFile.Read(EndpointFile.DefaultPath) ?? throw new InvalidOperationException("No agent service runs.");
using AgentServiceClient client = new(handshake, "desktop");

var session = await client.OpenSessionAsync(new("/home/dev/repo"), cancellationToken);
var run = await client.StartRunAsync(session.Id, TaskRequest.Message("Add a test for the parser."), cancellationToken);

await foreach (var happened in client.FollowAsync(session.Id, session.LastSequence, cancellationToken))
{
    if (happened.Type == ServiceEventTypes.ApprovalRequested)
    {
        await client.AnswerAsync(session.Id, run.Id, happened.Approval!.Id, approved: true, cancellationToken);
    }
    else if (happened.Type == ServiceEventTypes.RunEnded && happened.Run == run.Id)
    {
        Console.WriteLine($"{happened.Result!.Status}: {happened.Result.Summary}");
        break;
    }
}
```

A refusal of the service throws `AgentServiceException` with its status and the message of the service. A service that cannot be reached throws it without a status, and so does a client that is closed before the answer came. A request that its caller cancelled ends with `OperationCanceledException`.

A change whose answer did not come can have been made all the same, and so can one that is answered with a status from `500` on. Only the answer to a change says that it was made, and only a refusal with a status below `500` says that it was not. A client reads what the service has before it sends such a change again, because another client can have changed the same meanwhile.

`JoinSessionAsync` gets the session that is open on a [workspace](#workspace), or opens one, and says which of the two happened. `FindSessionAsync` only looks for it, and `OpenSessionAsync` fails when the workspace has one.

`ReleaseSessionAsync` gives up a session that the client opened, and says whether it is closed now: the service closes it when [nobody used it](#release-of-a-session). `CloseSessionAsync` closes a session whoever uses it, and its run ends as cancelled.

`UpdateSettingsAsync` and `UpdateSessionSettingsAsync` change single [settings](#settings) with a `PATCH`. `ChangeSettingsAsync` and `ChangeSessionSettingsAsync` replace the changes as a whole with a `PUT`. `ChangeProviderAsync` chooses the [provider](#provider-choice) that the runs call and its address, and `ChangeKeyAsync` changes only the [key of a provider](#key-of-a-provider).

A client that has no service yet starts one with `AgentServiceProcess`, as the desktop application does. It starts the program of the service, reads the handshake from the first line of its output, and stops the service when it is disposed: it asks the service to stop, and ends the process when the service does not stop in time. A stop ends the runs of every client of the service, so the application asks `GetSessionsAsync` first what works there.

```csharp
await using var service = await AgentServiceProcess.StartAsync(
    ServiceProcessOptions.For("service/MTPR.Agent.Service.dll", "--client-process", Environment.ProcessId.ToString()),
    cancellationToken);
using AgentServiceClient client = new(service.Handshake, "desktop");

await client.ChangeProviderAsync(new("local", "http://127.0.0.1:11434/v1/"), cancellationToken);

var check = await client.CheckProviderAsync(cancellationToken);
```
