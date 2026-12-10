# M13 — Provider Simulator: Operations

- [Back to index](index.md)

## Scope

This guide is for the developer who runs the provider simulator: to develop or to test a host of the agent without a key of a provider, to answer the agent as a responder, and to keep runs as recordings. How the simulator is designed is described in the [implementation details](../coding/m13_provider_simulator.md), and what its tests establish in the [testing guide](../testing/m13_provider_simulator.md).

The simulator is a tool for development. It is not part of the agent, and a host that is deployed does not use it.

## Starting the simulator

From the repository root:

```bash
dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release -- serve
```

The simulator says where it listens and which address belongs to which provider:

```text
Run 'run-20261209-180600' started. A responder answers its requests.
The provider simulator listens on http://127.0.0.1:8113/ and keeps its exchanges in '/home/dev/.local/share/MTPR.Agent/ProviderSimulator/simulator.db'.
Give a provider of the agent one of these addresses as its base address:
  openai             http://127.0.0.1:8113/openai/v1/
  gapgpt             http://127.0.0.1:8113/gapgpt/v1/
  openai-compatible  http://127.0.0.1:8113/openai-compatible/v1/
  local              http://127.0.0.1:8113/local/v1/
  anthropic          http://127.0.0.1:8113/anthropic/v1/
  google             http://127.0.0.1:8113/google/v1beta/
Press Ctrl+C to stop.
```

| Option of `serve` | Default | Meaning |
|-------------------|---------|---------|
| `--port <port>` | 8113 | The port on the local machine. With 0 the system picks a free one |
| `--database <file>` | A file in the application data of the user | Where the exchanges are kept |
| `--run <name>` | `run-` and the time of the start | The name of the run that requests are recorded in |
| `--replay <file>` | — | A recording that answers the requests; without it a responder answers |
| `--strict` | off | Refuses a request that is not the recorded one |
| `--answer-wait <seconds>` | 600 | How long a call waits for a responder, at most a day |
| `--context-tokens <tokens>` | — | The context of the simulated model; a longer request is refused |
| `--stream-delay <milliseconds>` | 0 | The pause between two chunks of a streamed answer |

- **Stopping.** Ctrl+C stops the simulator. A call that still waits loses its connection.
- **The database.** Without `--database` the file lies in the application data of the user: under `%LOCALAPPDATA%` on Windows, under `~/.local/share` on Linux and under `~/Library/Application Support` on macOS, in the directory `MTPR.Agent/ProviderSimulator`. Keep a database outside of the workspace that the agent works on. Inside of it the agent would read it and count it among its changes.
- **One simulator per database.** A second simulator on the same file does not start. Two simulators with two databases and two ports run side by side.
- **The local machine only.** The simulator listens on `127.0.0.1` and refuses a request from another machine and from a page in a browser. Whoever can start programs on the machine can read the conversations and answer the calls, so the simulator belongs on the machine of a developer.

Every other command talks to the running simulator. It finds the simulator through the database: name the same `--database` as for `serve`, or none for the default one. `--address http://127.0.0.1:8113/` names the simulator directly. The examples below run a command with `--no-build`, because the simulator that serves holds the files of the build.

## Giving a provider the address

A host gives the provider that it uses the address of the simulator as its base address, and any text as its key. Nothing else changes: the provider sends what it sends to its service.

| Provider of the agent | Base address | Key |
|-----------------------|--------------|-----|
| OpenAI | `http://127.0.0.1:8113/openai/v1/` | Any text |
| GapGPT | `http://127.0.0.1:8113/gapgpt/v1/` | Any text |
| OpenAI-compatible, for a hosted service | `http://127.0.0.1:8113/openai-compatible/v1/` | Any text |
| OpenAI-compatible, for a local server such as Ollama | `http://127.0.0.1:8113/local/v1/` | None |
| Anthropic | `http://127.0.0.1:8113/anthropic/v1/` | Any text |
| Google | `http://127.0.0.1:8113/google/v1beta/` | Any text |

- **The address ends with a slash**, as the default address of every provider does.
- **A key is checked, not known.** A request without a key is rejected as the service rejects it. The key itself is not compared with anything and is not stored.
- **Patience.** A call waits until a responder answered it. The HTTP client of the provider must wait as long: with the default timeout of 100 seconds a person who answers by hand is often too slow. Set the timeout of the HTTP client of the host to more than a responder needs, and `--answer-wait` to no less.

## Answering as a responder

A responder is whoever writes the answers of the model: an assistant on a real model, a person or a program. The responder sees what the agent sends, and what it answers is what the agent takes for the answer of its model.

1. Wait for the next request:

   ```bash
   dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release --no-build -- next --wait 300
   ```

   ````text
   Request 7: call 2 of the run 'fix-a-bug' to 'openai', model 'gpt-4o', 2769 + 0 tokens, waiting.
   The caller expects a complete answer.
   The request extends call 1 of the run by 2 of its 4 message(s):

   [assistant]
   ```tool_call
   {"name":"list_directory","arguments":{"path":"."}}
   ```

   [user]
   <tool_result id="call-1-1" status="Succeeded">
   README.md
   docs/
   </tool_result>
   ````

2. Write the answer into a file and send it:

   ```bash
   dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release --no-build -- answer 7 --file answer.txt
   ```

3. Repeat until the agent ends its run. `next` then says that no request waits.

- **The first request of a run is the task.** It carries the instructions of the agent, which say how a tool is called, and the task of the user. Every later request is shown as what it adds: the answer of the responder as the agent kept it, and what the agent did with it.
- **The whole conversation** of a request is shown by `show <request> --full`, and by `next --full`.
- **A long request belongs in a file.** The instructions of an agent are longer than what a terminal keeps and than what the tool of an assistant shows. With `--output <file>`, `next` and `show` write what they show to the file, as UTF-8, and say in one line what they wrote. The file holds what the latest command found, also that nothing waits, so an old request is never read for a new one.
- **An answer is the text of the model**, exactly as the model would write it. Give it with `--text`, with `--file`, or on the standard input when neither is named. The texts are read and written as UTF-8; in a console that uses another code page, a file is the safe way.
- **The reason of the end** is `stop` unless `--finish length` or `--finish filter` says that the answer was cut off or withheld.
- **A request that is sent again** extends the request before it by no message. This is the agent trying a failed call again.
- **Several requests can wait**, for example when two hosts use one simulator. `waiting` lists them, the oldest first, and `answer` takes the number of any of them.
- **A request is answered once.** After its answer, after its wait ran out and after its caller went away, a request refuses an answer.

| Command | What it does |
|---------|--------------|
| `waiting` | Lists the requests that wait for an answer |
| `next [--wait <seconds>] [--full] [--output <file>]` | Shows the oldest waiting request, and waits for one to arrive |
| `show <request> [--full] [--output <file>]` | Shows a request, and its answer when it has one |
| `answer <request> [--text <text> \| --file <file>] [--finish stop\|length\|filter] [--delay <milliseconds>]` | Answers a request with the text of the model |
| `answer <request> --fail status\|unreadable\|disconnect\|too-long [--status <status>] [--retry-after <seconds>] [--message <text>] [--after-chunks <chunks>]` | Answers a request with a failure |

A command ends with the code 0 when it did what it was asked for, with 1 when the simulator could not do it, and with 2 when the command line cannot be understood.

### A responder that is a program

The control interface is HTTP and JSON, under `/simulator/` on the address of the simulator.

```bash
curl "http://127.0.0.1:8113/simulator/next?wait=300"
curl -X POST "http://127.0.0.1:8113/simulator/exchanges/7/answer" -H "Content-Type: application/json" -d '{ "text": "The answer of the model." }'
```

- **A request** comes with its number in `id`, its conversation in `messages` and what it adds in `added`. A message has a `role` and a `text`.
- **A text is the list of its lines** in everything that the simulator writes. In what it reads, a text can be one string as well.
- **An answer** is `{ "text": ... }`, optionally with `"finish"` and `"delayMilliseconds"`, or `{ "failure": { "kind": "status", "status": 503 } }`.
- **No request in time** is answered with the status 204 and no content.
- **A problem** is answered with a status and with `{ "error": "..." }`: 400 for what cannot be used, 404 for what does not exist, 409 for what does not fit the state of the simulator, and 403 for a request that is not one of a local program.

The operations are listed in the [implementation details](../coding/m13_provider_simulator.md#responder-interface).

## Runs

Every request is recorded in the current run. A simulator starts with one run, and a new run is started while it serves:

```bash
dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release --no-build -- run fix-a-bug
```

| Command | What it does |
|---------|--------------|
| `runs` | Lists the runs with their numbers of exchanges, waiting requests and departures |
| `runs <run>` | Lists the exchanges of a run with their state and with what the simulator noted about them |
| `run [<name>] [--replay <run>] [--strict]` | Starts a run, which becomes the current one. Without a name it is named after the time of its start |

- **A name** starts with a letter or a digit and consists of at most 100 letters, digits, dots, underscores and hyphens. A name is used once.
- **One run per task.** Start a run before the agent starts a task. The requests of two tasks that run at the same time end up in the same run.
- **The state of an exchange** is `waiting`, `answered`, `expired` when no responder answered in time, or `abandoned` when its caller went away or the simulator stopped first.

## Recordings

A recording is a run as a text file.

```bash
dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release --no-build -- export fix-a-bug --output recordings/fix-a-bug.json
dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release --no-build -- import recordings/fix-a-bug.json --as fix-a-bug-kept
```

```json
{
  "format": "mtpr-provider-simulator-recording",
  "version": 1,
  "run": "fix-a-bug",
  "exchanges": [
    {
      "provider": "openai",
      "model": "gpt-4o",
      "added": [
        { "role": "system", "text": ["You are a coding agent working inside a software repository.", "..."] },
        { "role": "user", "text": ["Explain what the greeter does."] }
      ],
      "answer": { "text": ["```tool_call", "{\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}", "```"] }
    },
    {
      "provider": "openai",
      "model": "gpt-4o",
      "extends": 1,
      "added": [
        { "role": "assistant", "text": ["```tool_call", "{\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}", "```"] },
        { "role": "user", "text": ["<tool_result id=\"call-1-1\" status=\"Succeeded\">", "README.md", "docs/", "</tool_result>"] }
      ],
      "answer": { "failure": { "kind": "status", "status": 503 } }
    },
    {
      "provider": "openai",
      "model": "gpt-4o",
      "extends": 2,
      "added": [],
      "answer": { "text": ["The greeter greets by name."] }
    }
  ]
}
```

- **An exchange** is what its request adds to the conversation of the exchange that it `extends`, and its answer. The positions start with 1. The simulator writes every line of a text on a line of its own; the example is shortened.
- **A run with a waiting request** is not exported. Answer the request, or let its wait run out.
- **A recording that is stored** becomes a run of its own, under the name in the file or under the name after `--as`.
- **A script** is a recording whose exchanges have only an `answer`. It is written by hand and answers the requests of a run in their order, whatever they ask.

### Replaying

A simulator that is started with a recording answers from it:

```bash
dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release -- serve --replay recordings/fix-a-bug.json --strict
```

A run that is started while the simulator serves replays a run of the store:

```bash
dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release --no-build -- run fix-a-bug-again --replay fix-a-bug --strict
```

- **The answers come in the order of the recording.** The first request of the run gets the first answer, also when the first answer is a failure.
- **A departure** is a request that is not the request that was recorded at its place. Without `--strict` it gets the recorded answer anyway, and `runs` counts it; `runs <run>` says for every exchange which message differs. With `--strict` it is refused with the status 400, which ends the run of the agent.
- **A request beyond the end** of the recording is refused with the status 400.
- **Line ends do not make a departure.** A run that was recorded on Windows is the recorded one on Linux and on macOS, as far as the agent sends the same lines there.
- **Another provider does not make a departure.** A run that was recorded through one provider replays through every other one.
- **Bringing a recording up to date.** When the agent changed what it sends, replay the recording without `--strict`, look at the departures, and export the new run. It holds the new requests with the old answers.
- **What makes a replay depart** is whatever the agent sends differently in a second run: a path that contains a temporary directory, a time, the output of a command that changes, or a file that the first run changed and that was not put back.

## Failures

A responder, a script and a recording can answer a call with a failure.

| Failure | Answer | Command of a responder | What the agent does |
|---------|--------|------------------------|---------------------|
| A status | `{ "failure": { "kind": "status", "status": 503 } }` | `answer 7 --fail status --status 503` | Tries again for 408, 425, 429, 500, 502, 503, 504 and 529; gives up for every other status |
| A wait that is asked for | `{ "failure": { "kind": "status", "status": 429, "retryAfterSeconds": 20 } }` | `answer 7 --fail status --status 429 --retry-after 20` | Waits as long before it tries again, or gives up when the host has less patience |
| A late answer | `{ "text": ..., "delayMilliseconds": 120000 }` | `answer 7 --file answer.txt --delay 120000` | Tries again when the provider gave up first |
| An unreadable answer | `{ "failure": { "kind": "unreadable" } }` | `answer 7 --fail unreadable` | Tries again |
| A broken connection | `{ "failure": { "kind": "disconnect" } }` | `answer 7 --fail disconnect` | Tries again |
| A stream that breaks off | `{ "text": ..., "failure": { "kind": "disconnect", "afterChunks": 2 } }` | `answer 7 --fail disconnect --file answer.txt --after-chunks 2` | Gets the first chunks and a failure then; a stream is not tried again |
| A request that is too long | `{ "failure": { "kind": "too-long" } }` | `answer 7 --fail too-long` | Gives up |

- **Every failure has the form of its protocol**: the error object, the names and the status that the service uses.
- **The context of the model.** With `--context-tokens`, a request with more tokens is refused by the simulator itself and does not reach a responder.
- **Tokens are estimated**: four characters count as one token, for the request and for the answer. The simulator reports the estimate as the usage of a call, so the limits and the report of the agent work as with a provider.
- **The token limit of a request** cuts an answer that is longer, and the answer then ends for the reason `length`.
- **Google asks for a wait in the body of its error**, as the Gemini reference documents it, and the simulator does the same. Since M14 the Google provider of the agent reads the wait there.

## What the simulator keeps

- **The conversations.** The database holds every request as its conversation and its settings, and every answer. A conversation contains what the agent read in its workspace, so a database is as confidential as the workspace is.
- **No key.** The key of a provider is sent in a header or in the address of a request. Neither is stored, written to the output or exported.
- **Nothing of a rejected request.** A request that a protocol rejects is answered and written to the output with its reason, and not stored.
- **The address file.** A running simulator keeps a file with its address next to its database, named like the database with `.endpoint` at its end, and removes it when it stops.
- **Forgetting.** Stop the simulator and delete the database file. The next start creates a new one.

## What was not compared with a real service

The simulator and the providers of the agent were written from the same reading of the public API references of OpenAI, Anthropic and Google. No request was sent to a real service for this milestone, and no answer of the simulator was compared with one. A test that passes against the simulator shows that the provider and the simulator agree with each other. The following is known to be open, and is compared when a key exists:

- **The texts of errors.** The status, the form of an error and the names of its types follow the references. The messages are the ones of the simulator, apart from a few that the references quote.
- **Which requests a service rejects.** The simulator ignores a field that it does not know, accepts any model name and any key, and accepts the roles of a conversation in any order, an empty message and a conversation that starts with an answer. Services reject some of these.
- **The name of the token limit.** Newer models of OpenAI take the limit under another name than the one that the provider of the agent sends. The simulator reads both.
- **The numbers of tokens.** The usage is an estimate from the length of the text. A service counts with the tokenizer of its model.
- **The details of a stream.** The size and the timing of the chunks, the events that a service sends besides the text, and the fields of an event that the provider of the agent does not read.
- **The headers of an answer.** A service sends identifiers of the request and the state of its rate limits. The simulator sends neither. Whether the Gemini API asks for a wait in a header as well was not compared.
- **The limits of a service.** The size of a request, the rate of requests and the context of every model are not simulated, apart from the context that is set for the simulator.
- **Services that speak the protocol of OpenAI.** GapGPT, other hosted services and local servers differ from OpenAI in details. The simulator answers all of them as OpenAI documents it. The address of GapGPT and its answer to a request without a key are verified against the service in M14.
- **Encryption and HTTP/2.** The simulator speaks HTTP/1.1 without encryption.

Two things that the simulator showed about the agent itself, both of which M14 changed:

- The Google provider did not read the wait that the Gemini reference documents in the body of an error. It reads it now.
- The agent built its messages with the line ends of the system that it ran on, so the same task sent different bytes on different systems. A conversation reaches the model with line feeds now.

## Troubleshooting

| What happens | Why, and what to do |
|--------------|---------------------|
| `No simulator serves the database '...'.` | No simulator runs for that database. Start one with `serve`, name the database that it uses, or name its address with `--address` |
| `No simulator answers at http://127.0.0.1:8113/.` | The simulator of that database was ended without being stopped and left its address file behind. Start it again |
| `The database '...' cannot be used. Another simulator uses it.` | A simulator already serves that database. Use it, stop it, or name another database |
| `The simulator cannot listen on the port 8113.` | Another program uses the port. Name another one with `--port`, or 0 for a free one |
| The provider fails with the status 504 | No responder answered within the wait of the simulator. Answer sooner, or raise `--answer-wait` |
| The provider fails because its call did not finish in time | The HTTP client of the host gave up before the responder answered. Raise its timeout |
| The provider fails with the status 400 during a replay | The request departs from the recording in a strict replay, or the recording has no answer left. `runs <run>` says which message differs |
| The provider fails with the status 401 or 403 | It sent no key. Give it any text as its key, or use the address of the local server |
| The provider fails with the status 404 | The base address is not one of the addresses of the simulator, or it lacks the slash at its end |
| A request is refused with the status 403 and a sentence about the local machine or a browser | The request names an origin, or it is addressed by another name than `127.0.0.1` or `localhost` |
| The characters of an answer are wrong | The console does not use UTF-8. Give the answer with `--file` |
