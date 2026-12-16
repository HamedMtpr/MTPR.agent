# M13 — Provider Simulator: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of this milestone establish. They are written at four levels:

- **Rule scenarios** check one rule on a value that the test supplies: a text, the body of a request, a recording, or a database in a temporary directory.
- **Protocol scenarios** hand a protocol a request as it arrives, and read what the protocol writes as a client reads it.
- **Provider scenarios** start a simulator on a free port of the local machine and call it with the providers of the agent, through their real HTTP code. A responder that the test plays, or a script, answers.
- **Agent scenarios** run the agent as a host assembles it, with the production options of M12, against the simulator. The agent only reads its workspace, so these scenarios need no compiler and no Git.

No scenario sends a request to a real service, and none needs a key. How to run the tests and measure coverage is described in the [testing index](index.md).

## Texts and answers

- A text is written as the list of its lines and comes back unchanged, also an empty text and a text with the line ends of Windows.
- A text is read from one string and from a list of lines. Another form, and a line that is no string, are rejected.
- A message without a role or without a text is rejected.
- An answer leaves out what is not set, and a failure always names its kind.
- A name that is no kind of failure and no reason of an end is rejected.
- An answer needs a text or a failure. A failure with a status needs a status that reports a failure. A wait and a number of chunks cannot be negative.

## Recordings

- A script is a recording that holds only answers.
- A recording is written as text with one line of a conversation per line, with the same line ends on every system, and it is read back to the same text.
- A recording is written to a file and read from it.
- A text that is no recording is refused with the reason: text that cannot be read, another format, another version, an exchange without an answer, an answer that cannot be delivered, an exchange that extends one that does not come before it, and a message without a known role.
- An exchange can extend an earlier one by messages or by nothing.

## Conversations

- The hash of a conversation follows from the hash of the conversation before and from the next message.
- Another text, another role, another order and another split of the same characters are other conversations.
- Two texts that differ only in their line ends are the same conversation.
- Four characters count as one token, rounded up.
- A text is cut into pieces of one size, and a piece does not end between the two halves of a character.
- The name of a run consists of plain characters and has a longest length; a run without a name is named after the time of its start.

## Exchange store

- A new database is created with its directory, and an existing one keeps what an earlier simulator stored.
- A request that an earlier simulator left waiting is given up when the next one starts.
- A second store on the same file is refused, and so are a file that is no database and a database of another version. A store that was refused does not hold the file.
- A run is stored with its source; a name that is taken and a name that does not fit an address are refused, and a taken name gets a number where a free name is asked for.
- A request is stored as waiting, with its provider, its model, its settings and the estimate of its tokens.
- A request that continues an earlier one is stored as what it adds, and the longest conversation that it continues is the one that it extends.
- A request that is sent again adds nothing, and extends the latest request with the same conversation.
- A shorter conversation, a conversation with another beginning and the same conversation in another run extend nothing.
- The whole conversation of a request is collected along the requests that it extends.
- An answer is stored with its source, its note and the tokens that were delivered, and the numbers of a run follow.
- A recording is stored as a run whose exchanges have their answers, with the same hashes and sizes that the same requests have when they arrive from a provider. An exchange of a script has no conversation.
- A recording whose name is taken stores nothing.

## Reading a request

- A body that is no JSON object is rejected.
- A required text, a text that can be empty, an optional text, a list that is not empty, an optional object, a number inside its range, a whole number greater than zero and a value that is true or false are read, and each one is rejected in another form.
- A field that is null counts as missing.
- The settings of a request are its body without its conversation.

## Protocols

For each of the three protocols:

- A request is reduced to its conversation, with the instructions as the first message, and to its settings.
- The request of the agent is read as the agent sends it, with its unused settings sent as null where the protocol has them.
- A request without a key is rejected with the status of the service, and a key is accepted in every form in which the service takes it. A local server needs no key.
- Another path and another method are rejected.
- A body with another form is rejected with a sentence that names the field: a missing model, an empty conversation, a message that is no object, an unknown role, a content that is no text, and a setting outside its range.
- A complete answer has the fields of the service, with the usage and the reason of the end under the names of the protocol.
- The characters of every language are written as they are.
- A stream sends its events in the order of the service, and the reason of the end where the service sends it.
- An error has the form of the service, and its type follows from the status.
- A request that is too long is refused in the words of the service.

And for single protocols:

- The chat completions protocol reads the token limit under both of its names, stores the developer role as the system role, sends the usage of a stream only when it is asked for, and asks for a wait in a header.
- The Messages protocol rejects a request without the header that names the version of the API, and requires the token limit.
- The generate-content protocol takes the model and the operation from the path, reads the instructions under both of their names, accepts the key in the address, tells a stream of events from a stream that is a list, and asks for a wait in the body of the error.

## Calls of the providers

For every provider of the agent:

- A complete call gets the answer of the responder with the usage, and the responder sees the conversation as the agent sent it, whatever the protocol does with the instructions.
- A streamed call gets the answer in chunks that add up to the text, with the reason of the end at the end.
- A stream of an empty answer ends at once.
- The provider reads an answer that was cut off and an answer that was withheld, complete and streamed.
- An answer is cut off at the token limit of the request; the store keeps the answer as it was given and counts what was delivered.
- A call without a key is rejected with the status of the service, and nothing of it is stored. A local server answers without a key.

And for the simulator:

- The key of a provider is found neither in the database nor in a recording, a list of exchanges, the address file or the output, also when it is sent in the address and when its request is rejected.
- Another path below a provider is rejected in the error format of that provider.
- A generate-content stream that does not ask for events is a list of responses.
- A chat stream that asks for the usage gets it before the end marker.

## Responder

- A responder that asks for the next request gets nothing when none arrives, at once or after its wait.
- A responder that asks first gets the request that arrives while it waits.
- A responder that gives up its wait does not disturb the simulator, and a responder that still waits when the simulator stops is told so.
- The waiting requests are listed with the oldest first, each with what it adds, and a later request can be answered before an earlier one.
- For every provider, a request shows what it adds to the conversation before: everything for the first request, the answer and the result for the next one, and nothing for a request that is sent again.
- An answer is refused for a request that has its answer, for a request that does not exist, and when it has neither a text nor a failure.
- A responder can fail a call, and the caller gets the status.
- A call that no responder answers in time fails as a gateway that timed out, is stored as expired, and refuses a late answer.
- A call whose caller goes away is stored as given up.
- A call that waits when the simulator stops loses its connection, and the next simulator on the same database finds it given up.

## Failures

For every provider of the agent:

- A status reaches the provider as a failure with that status, for a complete call and for a stream.
- An unreadable answer fails the provider when it reads the body, complete and streamed.
- A broken connection fails a complete call as a request that was not answered.
- A stream that breaks delivers exactly its first chunks and fails then, for a break after two chunks, after one and before the first.
- A request that is too long is refused with the status of a rejected request.
- A late answer outlasts the patience of the provider, and the next call is answered.

And for single protocols:

- A wait that is asked for reaches the provider through the header, for the protocols that ask there.
- For Google the wait is in the body of the error and in no header, and the provider of the agent reads it there since M14.
- A request beyond the context of the simulated model is refused without a responder, in the words of the service, while a request that fits waits for one.

## Recovery of the agent

- For every provider, the agent tries again after an overloaded service, a rate limit, a server error, an unreadable answer and a broken connection, and completes its task. The request that it sends again adds nothing to the first one.
- For one provider of each protocol, the agent tries again after an answer that came too late.
- For every provider, the agent gives up after a request that is too long, a rejected request and a wrong key, without a second attempt.
- For every provider, the agent waits as long as the provider asks, and gives up when the provider asks for more patience than the host has. Since M14 this holds for Google as well.
- For every provider, the agent gives up after its last attempt.

## Agent runs

- For every provider, the agent completes a task with a responder behind its provider. The responder reads the task first and then what every step added, the retry after a failure adds nothing, and the usage that the simulator reported is the usage in the report of the run.
- A recorded run is written as text, read by another simulator with another database, and replayed strictly to the same outcome, the same number of steps and the same usage, without a departure. The run that replayed it is written as the same recording again.
- A run that was recorded through one provider replays strictly through every provider.

## Replay

- A script answers the requests in its order, whatever they ask.
- A request beyond the end of a recording is refused and noted.
- A request that departs gets the recorded answer, and the note says which message differs, or that the numbers of messages differ.
- A strict replay refuses a request that departs, and goes on with the next exchange.
- A request with other line ends is the recorded one.
- A run is started while the simulator serves: a run that replays a stored run, and a run that a responder answers again.
- A run is not started under a name that is taken or cannot be used, and not as the replay of a run that does not exist or that still waits for an answer. Such a run is not exported either.
- A recording is stored under its name, under its name with a number, and under another name. What comes out of the store is what went in.

## Control interface

- The status names the address, the database, the current run and the address for every provider.
- A program that speaks plain JSON reads a request with its text as lines, answers with a text as one string, and gets no content when nothing waits.
- An unknown operation, a number that is none, a request that does not exist and a wait that is no number of seconds are answered with a status and a sentence.
- A path that names no provider is answered with the names of the providers.
- A body that cannot be read is rejected, and so are an empty body and a name that cannot be used.
- A run is exported as the text of a recording.
- A request that names an origin, and a request that is addressed by another host name, are refused for the control interface and for a provider, and store nothing.
- The simulator is reached as `localhost` as well.
- A client says that no simulator answers when none does.

## The service

- The simulator listens on the loopback address, and nothing listens on its port on another address of the machine.
- A request from another machine, a request that names an origin and a request under another host name are refused; a request of the local machine is accepted under both of its names.
- The address is written next to the database and removed when the simulator stops, also when it is stopped twice.
- A run without a name is named after the time of its start, with a number when that name is taken.
- What happens to a request is written to the output line by line.
- A simulator does not start on a port that is taken, on a database that another simulator uses, under a run name that is taken or cannot be used, when its start is cancelled, and with a setting that cannot be used. What a failed start had opened is closed again.
- The settings have defaults, their smallest values are accepted, and each setting that cannot be used is named.

## Commands

- The help explains the commands.
- A command line that cannot be read is answered with the reason and with the exit code of a misuse: a missing or unknown command, an unknown option, an option without its value, a value that is no number, and a missing argument.
- A command says that no simulator serves a database, and that the simulator of a database does not answer any more.
- A simulator is served by a command and stopped by a cancellation. While it serves, the commands of a responder list the waiting requests, show the next one as what it adds and in full, and answer with a text, with a file and with the standard input; the commands for runs list the runs and the exchanges of one, export a run to the output and to a file, store a recording, and start a run that replays it.
- The commands that show a request write it to a file when one is named, without a byte order mark, and say in one line what they wrote. The file says that nothing waits when nothing does, and a file that cannot be written fails the command.
- A simulator that is served with a recording file answers from it.
- A simulator that cannot start ends the command with the reason: a database in use, a port in use, a recording that is missing or cannot be read, and a setting that cannot be used.
- The settings of a simulator and every form of an answer are read from the options of their commands.
- A signal that asks the process to stop becomes a cancellation.
- The program reports a command line that it cannot read.

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The coverage gate in CI fails below these values.
