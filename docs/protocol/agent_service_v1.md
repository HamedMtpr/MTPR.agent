# Agent service protocol, version 1

- [Back to index](index.md)

The agent service runs the agent in a process of its own, on the machine that has the repository, the .NET SDK and Git. A client drives it over this protocol: it opens a session on a workspace, starts a task, follows the events of the run, answers its requests for approval, stops it and reads how it ended. The desktop application, a UI in the browser and the console client are clients; none of them contains the agent. This document is for whoever writes a client. Whoever runs the service finds its options in the [operations guide](../operations/m15_agent_service.md).

## Version

The protocol has the version `1`. Its paths start with `/v1/`, and the handshake and `GET /v1/service` name the version in the field `protocol`.

Within a version the service may add paths, fields of a message and types of an event. A client ignores a field and an event type that it does not know. A change that a client of the version would misread, such as a field that is removed, renamed or given another meaning, comes with a new version and new paths, and the service names the version that it speaks.

## Transport

- HTTP/1.1 on the loopback address `127.0.0.1`, on a port that the service chooses at its start unless it is told one. The service does not listen on any other address, so another machine cannot reach it.
- Commands are requests with JSON bodies in UTF-8. The events of a session are [Server-Sent Events](https://html.spec.whatwg.org/multipage/server-sent-events.html).
- There is no encryption: the traffic does not leave the machine. Access from another machine needs encryption and credentials and is not part of version 1.

## Handshake

The service creates a secret of 32 random bytes at its start. It writes the handshake as the first line of its standard output, for the client that started it:

```json
{"protocol":1,"address":"http://127.0.0.1:51234/","secret":"q9W2h0yXxP6iCq1J4m2dX9-4hHqX0p8vXo3w0kz7r_U"}
```

It also leaves the handshake in an endpoint file, for a client that did not start it: by default `endpoint.json` in the directory `MTPR.Agent/Service` of the application data of the user (`%LOCALAPPDATA%` on Windows, `~/.local/share` on Linux, `~/Library/Application Support` on macOS). On Linux and macOS only the owner can read the file; on Windows it lies in the profile of the user, which other users cannot read. The service removes the file when it stops, unless another service has written its own handshake into it meanwhile.

A client reads the handshake with `ServiceHandshake.Parse`, or with `EndpointFile.Read`. A handshake of another version, or one without a secret, is refused. A secret is valid for one start of the service.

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
- A path is a full path on the machine of the service. The service and its client can have different current directories, so a relative path is refused.
- A refusal has the body `{"error":"<what is wrong, in words for the user>"}`.

| Status | Meaning |
|---|---|
| `400` | The request cannot be understood, or the agent cannot do it: a body that cannot be read, a path that is not full, a workspace that does not exist, a task that the agent refuses, settings that the agent refuses |
| `401` | The request lacks the secret |
| `403` | The request does not come from a program of the user |
| `404` | The path does not exist, or names a session, a run or a request for approval that does not exist |
| `405` | The path does not take requests of this method |
| `409` | The request conflicts with the state: a workspace that is open in another session or whose session is still being closed, a session that runs a task already, a session that is closed, a service that stops, a request for approval that was decided |

## Commands

| Method and path | Body | Answer |
|---|---|---|
| `GET /v1/service` | | `200` with [service](#service) |
| `POST /v1/service/stop` | | `202`; the service closes its sessions and stops |
| `GET /v1/settings` | | `200` with [settings](#settings) |
| `PUT /v1/settings` | the changes, as a configuration file | `200` with [settings](#settings); `400` when the agent would refuse them |
| `GET /v1/sessions` | | `200` with a list of [sessions](#session) |
| `POST /v1/sessions` | [open session](#open-session) | `201` with the [session](#session) and its `Location`; `400`; `409` when the workspace is open, or its session is still being closed |
| `GET /v1/sessions/{session}` | | `200` with the [session](#session); `404` |
| `DELETE /v1/sessions/{session}` | | `204` once the run that worked has ended as cancelled; `404` |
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
  "model": "deepseek-v4.1-flash",
  "approvalTimeoutSeconds": 600,
  "sessions": 1
}
```

`keySet` says whether the service has a key for the provider; the key itself is never shown. `model` is the model of the settings in effect, and `null` when the settings cannot be used. `approvalTimeoutSeconds` is `null` when a request for approval waits until its run stops.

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

`effective` is `null` and `problem` says why when the settings cannot be used; no run starts then. `PUT /v1/settings` replaces the changes as a whole: its body is an object in the form of a configuration file, and `{}` removes every change. The service keeps the changes in its data directory, so they outlive the service. Secrets are no settings: a key lies in an environment variable of the service, and a client never sends one.

### Open session

```json
{
  "workspace": "/home/dev/repo",
  "knowledge": { "directories": ["/home/dev/docs"], "memoryFile": "/home/dev/state/memory.json" },
  "checkpoints": "/home/dev/state/tasks"
}
```

A workspace has one session at a time. Without `knowledge` the runs have no knowledge tools, and without `checkpoints` the session runs coding tasks only.

### Session

```json
{ "id": "session-1", "workspace": "/home/dev/repo", "activeRun": "run-2", "lastSequence": 41, "runs": [ ... ] }
```

`runs` holds every [run](#run) of the session, the first one first. `lastSequence` is the number of its last event.

### Task

| Kind | Body |
|---|---|
| Coding task | `{"kind":"coding","text":"Add a test for the parser."}` |
| Engineering task | `{"kind":"engineering","text":"Fix the rounding.","engineeringKind":"bugFix","target":"src/Shop/Shop.csproj","identifier":"rounding"}` |
| Continuation | `{"kind":"continuation","identifier":"rounding"}` |

An engineering task without `engineeringKind` is of the kind `general`; the kinds are those of M11: `general`, `feature`, `refactoring`, `bugFix`, `regressionFix`, `testGeneration`, `migration` and `dependencyUpgrade`. Without `target` the agent finds the project, and without `identifier` the task gets a new one.

### Run

```json
{
  "id": "run-2",
  "session": "session-1",
  "task": { "kind": "coding", "text": "Add a test for the parser.", "engineeringKind": "general", "target": "", "identifier": "" },
  "client": "console",
  "startedAt": "2026-12-16T18:42:06.1234567+00:00",
  "state": "running",
  "result": null,
  "pendingApprovals": [ ... ]
}
```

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
  }
}
```

The status is `succeeded`, `failed`, `cancelled`, `iterationLimitReached` or `resourceLimitReached`. `usage` is `null` when the run ended before the agent reported anything, and `cost` is `null` when the settings give no price for the model.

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
| `agent` | `kind`, `iteration`, `message` | The agent reported what it does, such as `modelRequested`, `toolCompleted`, `permissionDenied` or `usageReported` |
| `approval.requested` | `approval` | The run waits for the approval of the user |
| `approval.answered` | `approvalId`, `approved`, `client` | A client answered a request |
| `approval.expired` | `approvalId` | Nobody answered in time; the request counts as denied |
| `run.ended` | `result` | The run ended |

The events come after a number: the query `?after=<number>`, or the header `Last-Event-ID` that the standard of the events provides. When both are given, the larger counts; without either, every event of the session comes. Then each event comes as it happens.

- **Reconnection.** A client that lost its connection connects again with the number of the last event that it has, and gets every event after it. A session lives in the service, not in a client, so a client that was closed finds its run again, with what it missed.
- **The end.** The events end when the session is closed: after the `run.ended` of the run that worked in it. A client that connects again then gets `404`, which says that the session is gone. When the service stops, it closes its sessions first, so the clients get the end of their runs.

## Approvals

A request for approval becomes the event `approval.requested`, and the run waits. Any client that holds the secret may answer; the first answer decides, and a later one gets `409`. A request that nobody answers within `approvalTimeoutSeconds`, ten minutes unless the service was started otherwise, counts as denied: the event `approval.expired` says so, and the audit log records it. A request of a run that was stopped takes no answer any more.

The run asks for one approval at a time, because it waits for the answer before it goes on. `pendingApprovals` of the run lists what waits.

## Runs

- A session runs one task at a time. A run that works makes another start `409`.
- A run reads the settings when it starts, so a change of the settings takes effect with the next run.
- `POST .../stop` asks the run to stop; it ends as cancelled at the next step of the agent. Stopping a run that ended changes nothing.
- Closing a session stops its run and waits for its end.

## A session with curl

```bash
MTPR.Agent.Service --settings ~/agent.json --endpoint-file ~/mtpr-endpoint.json &
ADDRESS=$(jq -r .address ~/mtpr-endpoint.json)
SECRET=$(jq -r .secret ~/mtpr-endpoint.json)
AUTH="Authorization: Bearer $SECRET"

curl -s -H "$AUTH" "${ADDRESS}v1/service"
curl -s -H "$AUTH" -H "Content-Type: application/json" -d '{"workspace":"/home/dev/repo"}' "${ADDRESS}v1/sessions"
curl -s -H "$AUTH" -H "X-MTPR-Client: curl" -H "Content-Type: application/json" -d '{"kind":"coding","text":"What does the parser do?"}' "${ADDRESS}v1/sessions/session-1/runs"
curl -N -H "$AUTH" "${ADDRESS}v1/sessions/session-1/events"
curl -s -H "$AUTH" -H "Content-Type: application/json" -d '{"approved":true}' "${ADDRESS}v1/sessions/session-1/runs/run-1/approvals/run-1-approval-1"
```

## The .NET client library

`MTPR.Agent.Client` holds the messages of the protocol and `AgentServiceClient`, which sends the commands and follows the events. It reconnects by itself: a connection that breaks is made again with the number of the last event, up to `ReconnectAttempts` times in a row with `ReconnectDelay` between them, and the events end when the session is gone.

```csharp
var handshake = EndpointFile.Read(EndpointFile.DefaultPath) ?? throw new InvalidOperationException("No agent service runs.");
using AgentServiceClient client = new(handshake, "desktop");

var session = await client.OpenSessionAsync(new("/home/dev/repo"), cancellationToken);
var run = await client.StartRunAsync(session.Id, TaskRequest.Coding("Add a test for the parser."), cancellationToken);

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

A refusal of the service throws `AgentServiceException` with its status and the message of the service; a service that cannot be reached throws it without a status.
