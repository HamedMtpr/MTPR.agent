# M13 — Provider Simulator: Coding

- [Back to index](index.md)

## Scope

M13 adds a tool that stands in for the providers of the agent. Up to M12 every test replaced the model inside the agent, behind the provider, and the code that builds a request, sends it and reads the answer of a service ran only against answers that a test wrote by hand for one provider. The simulator is a program outside the agent that answers over HTTP. A host gives a provider the address of the simulator instead of the address of its service, and the agent is tested through the calls that it really sends, without a key and without a payment.

The agent does not change in this milestone, and it does not know that the simulator exists.

| Roadmap deliverable | Design |
|---------------------|--------|
| Simulator service | One process that listens on the local machine and gives every provider a path of its own; see [The service](#the-service) |
| Chat completions protocol | The requests, answers, streams and errors of OpenAI, GapGPT, OpenAI-compatible services and local servers; see [Chat completions](#chat-completions) |
| Anthropic protocol | The requests, answers, streams and errors of the Messages API; see [Messages](#messages) |
| Google protocol | The requests, answers, streams and errors of the Gemini API; see [Generate content](#generate-content) |
| Streamed answers | An answer in chunks, in the events of each protocol; see [Streamed answers](#streamed-answers) |
| Exchange store | A SQLite database that keeps every request as what it adds to its conversation, with its answer; see [Exchange store](#exchange-store) |
| Responder interface | A control interface over HTTP and commands that use it; see [Responder interface](#responder-interface) |
| Recording and replay | A run as text that is kept under version control, and a run that is answered from it; see [Recording and replay](#recording-and-replay) |
| Simulated failures | A status, a wait that is asked for, a late answer, an unreadable answer, a broken connection and a request that is too long; see [Simulated failures](#simulated-failures) |
| Documentation | This document for contributors, the [operations guide](../operations/m13_provider_simulator.md) for whoever runs the simulator or answers as a responder, and the [testing guide](../testing/m13_provider_simulator.md) |

## Concepts

- **Provider**: one of the services that the simulator stands in for: OpenAI, GapGPT, an OpenAI-compatible service, a local server, Anthropic and Google.
- **Protocol**: the form of the requests and the answers of a service. Six providers speak three protocols.
- **Conversation**: the messages of a request in the form that all protocols have in common: a role and a text.
- **Exchange**: one call of a provider: the request, reduced to its conversation and its settings, and the answer.
- **Answer**: the text of the model with the reason of its end, or a failure. An answer can be late as well.
- **Run**: the exchanges of one task of the agent, under a name. New requests are recorded in the current run.
- **Responder**: who writes the answers of a run: an assistant on a real model, a person or a program.
- **Recording**: a run as text.
- **Script**: a recording that holds only answers. It answers the requests of a run in their order, whatever they ask.
- **Replay**: a run whose answers come from a recording.
- **Departure**: a request of a replay that is not the request that was recorded at its place.
- **Control interface**: the HTTP interface through which a responder and a developer work with the store.

## The service

- **One process, one port.** The simulator listens on one port of the local machine and answers every provider there. The first part of the path names the provider and takes the place of the host name of the real service; the rest of the path is the path of the service.
- **The local machine only.** The simulator binds to the loopback address and to nothing else. It reads no settings file and no environment variable, so nothing but its options decides where it listens.
- **Nobody but a local program.** The simulator has no keys and no accounts, so nothing else stands between it and whoever reaches its port. A request is refused when it does not come from the local machine, when it names an origin, as a page in a browser does, and when it is addressed by another host name than the local one, as a page does that reaches the simulator under a name of its own.
- **One simulator per database.** The simulator takes its database for itself when it starts and keeps it until it stops. A second simulator on the same file fails at once and says why.
- **Found by its database.** A running simulator writes its address into a file next to its database and removes the file when it stops. Its commands read the file, so they need no port.
- **A free port for tests.** With the port 0 the system picks a free port. A test starts a simulator inside its own process, reads the address, and disposes the simulator at its end.
- **Requests are answered side by side.** A request that waits for a responder holds no thread and blocks no other request.
- **Stopping.** A request that still waits when the simulator stops loses its connection and is stored as given up. A responder that waits for a request is told that the simulator stops.
- **One line per event.** What happens to a request is written to the output of the simulator: that it arrived, how it was answered, and why a request was rejected. A key is never part of a line.

## Protocols

### What a protocol does

- **It checks a request as the service does.** The path, the method, the way the key is sent and the form of the body are checked, and a request that the service would reject is answered with the status and in the error format of the service. A provider that builds a wrong request fails against the simulator as it would fail against the service.
- **It reduces a request to its conversation.** Every protocol has its own place for the instructions and its own names for the roles. The simulator stores the instructions as the first message of the conversation and uses three roles: system, user and assistant. The store, the responder and a recording therefore do not depend on the protocol.
- **It keeps the settings.** The body of a request without its conversation and its model is stored as it arrived, so the settings of a call can be looked up later.
- **It writes an answer in the format of the service**: complete, as a stream, or as an error.
- **A rejected request is no exchange.** It is answered and written to the output, and nothing of it is stored.

| Provider | Protocol | Path after the name of the provider | Key |
|----------|----------|-------------------------------------|-----|
| `openai`, `gapgpt`, `openai-compatible` | Chat completions | `/v1/chat/completions` | `Authorization: Bearer`, required |
| `local` | Chat completions | `/v1/chat/completions` | Not required |
| `anthropic` | Messages | `/v1/messages` | `x-api-key`, required, together with `anthropic-version` |
| `google` | Generate content | `/v1beta/models/{model}:generateContent` and `:streamGenerateContent` | `x-goog-api-key` or `key` in the address, required |

- **Any key is accepted.** The simulator cannot know which keys are valid, so it checks that a key is sent in the way of the service, and nothing more. A wrong key is simulated as a failure with the status of the service.
- **Text only.** A message is a text. A request with another kind of content, such as an image or a call of a tool of the service, is rejected with a message that says so. The agent sends text only.

### Chat completions

- **Request.** The model and the messages are required; a message has one of the roles `system`, `developer`, `user` and `assistant`, and `developer` is stored as the system role. The temperature, the token limit under both of its names, the stream flag and the stream options are read and checked when they are present; a setting that is `null` counts as missing, which is how the agent sends the settings that it does not use.
- **Answer.** A chat completion object with one choice, the finish reason and the usage.
- **Stream.** A chunk with the role, a chunk for every piece of the text, a chunk with the finish reason, and the end marker. The usage is sent in a chunk of its own, and only when the stream options ask for it.
- **Error.** An error object with a message, a type, a parameter and a code. A request that is too long is refused with the code for a context that is exceeded.
- **A wait** is asked for in the `Retry-After` header.

### Messages

- **Request.** The model, the token limit and the messages are required; the instructions are a field of their own, and a message has the role `user` or `assistant`. Without the header that names the version of the API a request is rejected, as without the key.
- **Answer.** A message object with one block of text, the stop reason and the usage.
- **Stream.** The events of a message in their order: the start of the message, the start of the block, a ping, a delta for every piece of the text, the end of the block, the delta of the message with the stop reason and the usage, and the end of the message. Every event carries its name both in front of its data and inside it.
- **Error.** An error object whose type follows from the status, including the status of an overloaded service.
- **A wait** is asked for in the `Retry-After` header.

### Generate content

- **Request.** The path names the model and the operation. The contents are required; a content has parts of text and the role `user` or `model`, and the instructions are read under both of the names that the API accepts. The settings of the generation are read from their own object.
- **Answer.** A response with one candidate, the finish reason and the usage.
- **Stream.** A response for every piece of the text, and a last response with the finish reason and the usage. A request that asks for events gets them; a request that does not gets the list of the responses, as the API sends it.
- **Error.** An error object with the status as a number and as a name.
- **A wait** is asked for in the details of the error, as the API documents it, and not in a header.

## Streamed answers

- **Chunks of one size.** The text is cut into pieces of a number of characters that is a setting. A piece never ends between the two halves of a character outside the basic plane.
- **A pause between chunks** is a setting, so that an application that shows a stream can be watched while it does.
- **An empty answer** is a stream without a piece of text: the events of the beginning and of the end.
- **The reason of the end** comes where each protocol sends it, with the name that the protocol uses for a finished answer, for an answer that was cut off and for an answer that was withheld.

## Usage

- **An estimate.** The simulator reports four characters as one token, rounded up, for the request and for the answer. This is the estimate that the agent itself uses for a provider that reports nothing, so the limits and the report of M12 see the numbers that they would calculate.
- **In the form of each protocol.** The usage is part of a complete answer, and of the end of a stream where the protocol sends it there.
- **The token limit of a request is applied.** An answer that is longer than the limit is cut off there and ends for the reason that the limit was reached, as a provider ends it. The store keeps the answer as it was given and counts what was delivered.
- **The context of the simulated model** is a setting. A request with more tokens is refused as a model with that context refuses it, without reaching a responder.

## Exchange store

- **A SQLite database in one file**, read and written through the data library of the .NET platform, without an object mapper. The store has two tables, one for the runs and one for the exchanges. Every statement is a constant, and every value reaches the database as a parameter.
- **Why a database.** A request and its answer belong together and change together, a responder and the simulator work on them at the same time, and the store is asked questions that single files do not answer: what waits, what belongs to a run, and what a request was answered with.
- **A request is stored as what it adds.** Every request of an agent repeats the whole conversation so far. The store hashes a conversation message by message, each hash from the hash before, and so finds the longest earlier request of the run whose whole conversation is the beginning of the new one. It stores the position of that request and the messages that follow. The conversation of a long run is stored once, a responder is shown only what is new, and the whole conversation of any request is collected along the requests that it extends.
- **A request that is sent again adds nothing.** It extends the request with the same conversation by no message. This is what the retry of a failed call looks like.
- **A request that continues no earlier one starts a conversation.** This is the first request of a run, and also the request of a reviewer, which has its own instructions.
- **Line ends do not tell two conversations apart.** The agent builds its messages with the line ends of the system that it runs on, so a run that was recorded on one system would otherwise never be the recorded one on another. The texts are stored as they arrived.
- **States.** A request waits, is answered, expired because no responder answered in time, or was given up because its caller went away or the simulator stopped. Every state but the first has an answer, so that a run can be replayed with what the agent really got.
- **No key.** Only the conversation and the settings of the body are stored. The headers and the address of a request, which is where every protocol sends a key, are not.
- **Left behind.** A request that still waits in the database when a simulator starts was left by a simulator that did not stop in order. It is stored as given up, because nobody waits for its answer any more.
- **A version.** The database carries the version of its tables. A database with another version is refused instead of being read wrongly.

## Where an answer comes from

A request is stored first and answered then. Three sources are asked in this order:

1. **The recording** of a run that replays one. It decides about every request of its run, also about one that would be too long, so that a replay never leaves the order of its recording.
2. **The simulator itself**, for a request that is longer than the context of the simulated model.
3. **A responder.** The call waits.

A waiting call ends in one of three ways, and whichever comes first takes it:

- **A responder answers it.** The answer is stored and delivered.
- **The wait runs out.** The simulator answers with the status of a gateway that got no answer in time, which the agent takes as a failure that can pass, and stores the request as expired.
- **The caller goes away, or the simulator stops.** The request is stored as given up, with a broken connection as its answer.

A replay supplies the answers of its recording in their order:

- **The recorded request** gets the recorded answer. Two requests are the same when their conversations are.
- **An exchange of a script** has no request and fits every request.
- **A request beyond the end of the recording** is refused.
- **A departure** is noted with the exchange, together with the first message that differs or the two numbers of messages. In a strict replay the request is refused; otherwise it gets the answer that was recorded at its place.
- **A refusal has a status that the agent does not try again**, so a run that left its recording stops at once instead of asking again.

## Responder interface

- **The control interface is HTTP.** Its paths lie next to the paths of the providers, under a beginning of their own, and its values are JSON. A responder that is a program needs nothing but an HTTP client.
- **The commands are clients of it.** Only the command that serves opens the database. Every other command finds the running simulator and asks it. The database has one owner, and a command and a program see the same thing.
- **Waiting for the next request.** A responder asks for the oldest waiting request and says how long it is ready to wait. The answer comes as soon as a request arrives, so a responder does not ask again and again.
- **What is new, and all of it.** A request is shown with the messages that it adds, and with its whole conversation where that is asked for. A list of requests carries only what each one adds.
- **A text is the list of its lines.** This is its form in every value that the simulator writes; a text that is sent as one string is read as well.
- **An answer is given once.** A request that does not wait any more refuses a second answer, and says so.
- **Problems have a status and a sentence.** What cannot be used, what does not exist and what does not fit the state of the simulator are told apart by the status, and the sentence says what the caller can change.

| Operation | What it does |
|-----------|--------------|
| `GET /simulator/status` | The address, the database, the current run, the number of waiting requests and the addresses for the providers |
| `GET /simulator/waiting` | The requests that wait, the oldest first |
| `GET /simulator/next?wait=<seconds>` | The oldest waiting request with its conversation; waits for one to arrive, and answers without content when none does |
| `GET /simulator/exchanges/<number>` | One exchange with its conversation |
| `POST /simulator/exchanges/<number>/answer` | Answers a waiting request |
| `GET /simulator/runs` | The runs with their numbers of exchanges, waiting requests and departures |
| `POST /simulator/runs` | Starts a run, which becomes the current one; with the name of a stored run it replays that run |
| `GET /simulator/runs/<name>/exchanges` | The exchanges of a run in their order |
| `GET /simulator/runs/<name>/recording` | The run as a recording |
| `POST /simulator/recordings?as=<name>` | Stores a recording as a run |

## Recording and replay

- **Every run is recorded.** Recording is not a mode: the store is the record.
- **A recording is JSON that a person reads.** It names its format and its version and lists the exchanges in the order of their requests. An exchange has the provider, the model, whether a stream was asked for, the position of the exchange that it extends, the messages that it adds, and its answer.
- **One line of a conversation is one line of the file.** A text is written as the list of its lines, so a change of one line of a prompt is one changed line of the recording, and a version control system shows it.
- **The instructions are written once.** A recording has the form of the store: every request is what it adds.
- **The same run is the same text.** A recording holds no time and no number of the store, and it is written with the same line ends on every system.
- **A run with a waiting request is not written.** It is not finished.
- **A recording comes back as a run of its own.** A replay reads it from the store, as it reads a run that was recorded there. A recording that is stored under the name that it carries gets a number behind that name when a run has it already; a name that is given for it has to be free.
- **Every protocol carries the same conversation.** A run that was recorded through one provider is the recorded run through every other one.
- **A replay is recorded too.** A run that replayed a recording with departures is written as a new recording, which is how a recording is brought up to date after the agent changed.

## Simulated failures

A failure is an answer. A responder gives it, a recording holds it, and a script names it.

| Failure | What the simulator does | What the agent makes of it |
|---------|-------------------------|----------------------------|
| Status | Answers with the status, in the error format of the protocol | A failure of the model call with that status; tried again for the statuses of a busy or failing service, and not for a rejected request |
| Asked wait | Adds the wait to a status, where the protocol asks for it | The wait before the next attempt, for the protocols that ask in a header |
| Late answer | Waits before it answers | The provider gives up when its patience ends; tried again |
| Unreadable answer | Sends half of an answer, or an event whose data is cut off | The answer cannot be read; tried again |
| Broken connection | Closes the connection before the answer of a complete call; ends a stream after its first chunks | The call got no answer; tried again. A stream delivers its first chunks and fails then |
| Request too long | Refuses the request as the protocol refuses a context that is exceeded | A rejected request; not tried again |

- **A stream breaks at a known place.** A connection that is cut can take with it what was sent but not read yet, so the caller would see fewer chunks than were sent. The simulator announces one byte more than it delivers instead: the caller reads every chunk, and then finds that the response ended too early.
- **A late answer ends when its caller leaves.** The simulator does not keep waiting for a caller that gave up.

## Composition

A test starts a simulator in its own process, gives a provider of the agent its address, and answers as a responder or from a script.

```csharp
await using var simulator = await SimulatorHost.StartAsync(new SimulatorOptions
{
    Port = 0,
    DatabasePath = Path.Combine(directoryOutsideTheWorkspace, "simulator.db"),
});

using HttpClient http = new() { BaseAddress = new Uri(simulator.UrlOf(ProviderProfile.OpenAi)) };
var model = new OpenAiLanguageModel(http, new OpenAiOptions { ApiKey = "any-text" });

// The agent calls its provider, and the call waits.
var call = model.CompleteAsync(request, cancellationToken);

// A responder reads what waits and answers it.
using var responder = simulator.CreateClient();
var waiting = await responder.NextAsync(TimeSpan.FromSeconds(30), cancellationToken);

await responder.AnswerAsync(waiting!.Id, SimulatedAnswer.Of("Hello."), cancellationToken);

var response = await call;
```

A test that needs no responder names the answers in their order, or replays a recording that is kept with the tests.

```csharp
var scripted = new SimulatorOptions
{
    Port = 0,
    DatabasePath = databasePath,
    Replay = Recording.OfAnswers(
        SimulatedAnswer.Failing(FailureKind.Status, status: 503),
        SimulatedAnswer.Of("The answer after the retry.")),
};

var replayed = scripted with { Replay = Recording.Load("recordings/fix-a-bug.json"), Strict = true };
```

| A test or a tool uses | For |
|-----------------------|-----|
| `SimulatorHost`, `SimulatorOptions` | Starting a simulator, reading its address, and stopping it |
| `ProviderProfile` | Naming a provider and getting the base address for it |
| `SimulatorClient` | The control interface: the waiting requests, the answers, the runs and the recordings |
| `SimulatedAnswer`, `SimulatedFailure`, `FailureKind`, `AnswerFinish` | Saying what a call is answered with |
| `Exchange`, `ConversationMessage`, `ExchangeStates`, `AnswerSources` | Reading a request, its conversation and what became of it |
| `SimulatorRun`, `SimulatorStatus` | Reading the runs of the store and the state of the simulator |
| `Recording`, `RecordedExchange` | Reading, writing and building recordings and scripts |
| `SimulatorException`, `SimulatorProblem` | What the simulator could not do, and what kind of problem that is |

## Design decisions

- **A program outside the agent, not a model inside it.** A scripted model inside the agent leaves out the code that fails against a real service: the address, the headers, the body and the reading of a stream. Only a counterpart that speaks HTTP runs that code.
- **A path per provider.** One port is easier to start, to find and to close than six, and the name of the provider in the path says which service a request was meant for.
- **Strict about requests.** A simulator that accepted every request would let a provider pass that sends a wrong path or forgets a header. The checks are what makes a passing test mean something.
- **One conversation for three protocols.** The store, the responder and a recording work on roles and texts. A protocol is the way in and the way out, and nothing in between knows which one a request came through.
- **Text only.** The agent sends text, and a simulator that guessed at kinds of content that nothing sends would be untested. A request with another kind of content is rejected, so the gap is noticed on the day on which a provider starts to send it.
- **SQLite.** It needs no server and no installation, keeps everything in one file that can be copied and deleted, and is safe when a process stops in the middle of a write. Its tables are few and fixed, so an object mapper would add more than it saves.
- **What a request adds, not the whole request.** The conversation of a run grows with every call. Stored in full, a run would take the square of its length, and a responder would have to find the new part of every request by itself.
- **The control interface is the only way to the store.** A second process on the database would need the rules of the first one: which request waits, and who is about to answer it. One owner and an interface for everybody else keeps those rules in one place.
- **A recording is text with one line per line.** A recording that becomes a regression test is reviewed like code. A conversation in one string per message would show every change as one changed line of thousands of characters.
- **A replay follows its order.** The agent is sequential, and a recording is the sequence of what it asked. Looking an answer up by its request would hide that a run asked the same thing twice or in another order.
- **A departure is refused with a status that is not tried again.** A run that left its recording should stop and be looked at. A status of a busy service would make the agent ask again and leave the recording further.
- **The usage is the estimate of the agent.** A tokenizer per model would be more exact and would still not be what a service charges. The same estimate on both sides keeps the limits of a test predictable.
- **A break that the caller can count.** A test of a broken stream has to say how much arrived before the break. Only a break at a known place lets it.
- **No key is kept.** The simulator needs no key, and a key that is not stored cannot leak from a database, a recording or an output.
- **The local machine, and no login.** A login would be one more thing to configure for a tool that is started and stopped with a test. Refusing everything that is not a local program is what protects the conversations that the simulator holds.
- **A tool, not a part of the product.** The simulator lies beside the sources of the agent, the agent does not refer to it, and it is not shipped. It is built, tested and measured like the rest of the code, because the tests of the agent rely on it.
- **The HTTP server of the platform.** Streams, broken connections and requests that wait are what the server of ASP.NET Core is built for. It is part of the SDK, so it adds no package.

## Limitations

- The simulator and the providers of the agent were written from the same reading of the public API references. Together they show that the two agree, not that a real service answers in the same way. What was not compared with a real service is listed in the [operations guide](../operations/m13_provider_simulator.md#what-was-not-compared-with-a-real-service).
- A message is a text. Calls of tools of a service, images and other kinds of content are rejected.
- Any key is accepted, and any model name. A wrong key and an unknown model are simulated only as a failure that is asked for.
- A field that a protocol does not know is ignored. Some services reject it.
- The rules of a service about a conversation are not simulated: the order of the roles, the first message and an empty message are accepted.
- The usage is an estimate from the length of the text, the same for every model.
- A chunk of a stream has a fixed number of characters. What a service sends besides the text, such as a part of its reasoning, is not simulated.
- One run is the current one. Requests of two tasks that run at the same time are recorded in the same run and cannot be told apart by the simulator.
- One responder answers at a time. Two responders that ask for the next request get the same one.
- A replay expects the requests of its recording in their order. An agent whose requests depend on the time, on the machine or on chance departs from it.
- The Google provider of the agent reads the wait that a busy service asks for from a header only. The Gemini reference documents the wait in the body of the error, which is where the simulator sends it, so the agent tries a busy Google again after its own wait.
- The simulator speaks HTTP/1.1 without encryption, on the local machine.
