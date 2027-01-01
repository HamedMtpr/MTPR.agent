# D2 — Agent Chat UI: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of this milestone establish. They use the four levels of the [guide of D1](d1_desktop_shell.md) and one more:

- **Rule scenarios** check one rule on a value that the test supplies: what a conversation keeps, the lines of a difference, the direction of a paragraph.
- **Protocol scenarios** start the real service inside the test process and send it the new commands with the client library.
- **Presentation scenarios** run the view models of the chat against that service, with a scripted model, on one thread as the user interface does.
- **Window scenarios** open the window on the headless platform of Avalonia, click with the mouse, use the keyboard, and read what the window shows.
- **Recorded conversations** let the agent answer several messages with what a model answered once, and verify the changes with real builds and tests.

No scenario needs a key, a model or a network beyond the local machine. How to run the tests and measure coverage is described in the [testing index](index.md).

## The conversation

- **What the next message knows.** The state of a message starts with everything that the user wrote and the agent answered, with every step of the message before it, and with the same instructions as long as nothing changed. With the third message the steps of the first one are shortened, and what was said stays in full.
- **A run that ended early** leaves a conversation that a provider accepts: a call without a result gets one, the message gets an answer that says that the run ended here, and the next message tells the model why it ended and which of its changes nobody verified. A text that was no accepted answer is not kept in full.
- **The digest.** Another service, another model or another form of the tool calls goes on with a digest, and so does a conversation whose kept part would leave less than a quarter of the limit to the run. The digest leaves out the oldest messages first and always holds the last one.
- **Files that changed meanwhile.** A file that changed between two messages, and not through the agent, is named to the model; one that was only committed is not. The states are read from a real repository, also when the workspace is a folder of it. When Git fails, is too slow, warns in the middle of its list, or knows no commit, and when too many files changed, there is no note and no failure.
- **When a message is done.** A message that changed nothing ends with its answer. One that changed a file needs the build, the tests and the review, which gets the earlier messages with the task. What an earlier message verified stays verified as long as the files keep their content.
- **The names of the changed files.** A file that the calls of a message wrote in several ways is named once, as Git names it. Two files whose paths differ only in the case of a letter are both named. A path that no file can have is kept as it is written, and the message ends with its answer.
- **A refusal of native tools** during a conversation lets the next message ask in text, unless the service answered natively before.

## Tool calls and what they changed

- **The report of a call.** The event of a call that starts has its arguments, and the event of its end has its status, its result, the changes of files, the messages of the compiler and the sum of the tests. A step of `verify_change` names its call. What the model writes beside its calls is logged before they run. A call in another form beside calls that the agent reads is no part of it: the model is told that this one was not executed.
- **Differences.** The difference between two texts leads from one to the other for any texts, is the shortest one as long as the texts are not too different, numbers its lines, and counts a line whose ending alone changed. A file that is no text, or too large, is named without a difference.
- **What a command changed.** A command that changes files by itself leaves their names in its report, without the files that Git ignores. A file that another program holds open is read. A call records only what it really changed, whether it failed or succeeded, and one that left every file as it was reports no change.
- **Limits and secrets.** Secrets are removed before anything is shortened, so that no cut leaves half of one. Long arguments, results, differences and lists are shortened and say how much is missing.
- **Hidden characters** are shown as their number in arguments, paths, commands and differences, and the characters that Persian text needs stay.

## Approvals

- **The change that is approved.** A request for a file that is written, edited, deleted or moved, or whose packages change, carries the change, and a host that shows only text still gets the text. The secrets of the settings are not in it.
- **Exactly this content.** When the file changed, or somebody created it, while the user was asked, the call changes nothing and tells the model to read the file again. This holds for each file of a package update: when one of them changed, none is written. A byte order mark and the line endings stay as they were.
- **Nothing to approve.** Nobody is asked about a write or an edit that leaves the text as it is, or about a call that names a directory in the place of a file, and nothing is written.
- **The automatic mode** writes and edits files, builds, tests and evaluates a project without a question, asks before a file is deleted or moved, a package is updated, Git changes something or a command runs, and follows the rules of the settings, whether they forbid more or allow more. A path below `.git` is refused in every mode, also when a link leads there and when the call has another name for the directory.

## The host, the service and the console

- **Messages in a session.** A message goes on with the messages before it, also when it is sent from the console, and names its conversation and its number. A task of its own between two messages leaves the conversation as it is, and a message whose run cannot start leaves its number to the next one. A second message is refused while the first one is answered.
- **Another provider** lets the conversation go on with a digest, and the same provider does not.
- **Settings of a session.** A permission mode and limits hold from the next run on, for this session only, and are read back as they were set. Every other setting is refused with its name, and a limit of the cost without a price as well. What cannot be used changes nothing. When the price is gone since the limit was set, because the settings of the service name another model, the settings of the session say why no run starts, and the permission mode and the other limits are changed all the same.
- **Changes of single settings** leave every other setting as it is, for a session and for the service. A section changes setting by setting, a list as a whole, and a setting that is taken back is the one of the service or of its files again. Four clients that change different settings at the same moment, twenty times each, lose none of them. The names of settings keep the case of their letters, so two spellings of a model stay two entries, and a name that comes twice in a section is refused.
- **The protocol.** An event reads the same after it was sent. A client reads the messages of a service that does not know the new fields.
- **The console client** shows the difference before it asks, the files that a call changed and those of the whole message, and never sends a control character of the agent to the terminal.

## The view models of the chat

- **A message and its answer.** The chat shows live what the agent does and its answer, goes on with the conversation until the user starts a new one, keeps what the user writes meanwhile and leaves it to the user to send it after the run, and shows what the service refused without losing the message. It shows the runs of other clients, and marks a task that is no message.
- **A message right after a change.** The user chooses *Manual* in place of the automatic mode and sends a message while the choice is still on its way: the message waits, and its run asks before it writes. The same holds for the settings of the service that were saved a moment before. When the service refuses the change, or does not confirm it, no run starts, the message stays in its field, and the chat says why. When the service confirmed the change and only the reading after it fails, the message is sent. A refusal that the user could read before does not hold a message back. What the user changes after a message does not count for its run, and a message whose chat left the session while it waited is not sent.
- **A run that works when the chat comes.** The tests hold back the events that a real service sends. Before the first one arrives the chat shows that the agent works: no message can be sent, and the stop goes to the run that the service named. The starts and the ends of earlier runs change nothing about that, not for a moment, and a session whose runs all ended never looks busy. When the run ends while the chat still reads, the user can send the next message, and when another client started a run since then, the chat goes on with that one. The earlier runs stand in the chat with their steps, their answers and what the conversation cost. The user is asked only about a request that still waits, and one that was answered before stands at its call with the answer. A message that is sent while the chat still reads counts as a run until the service answered it. A stop that fails after the user went to another session says nothing there, and the answer to a request goes to the session that asked.
- **The steps.** Calls, what the model wrote, and notices stand in their order, and the steps of a call below it. A denial is told once. The decision about a request stands at its call. A call opens by itself when it changed files, when a build has errors or when a test failed, stays open when the user opened it, and only the newest plan is open. A long run leaves out its oldest steps and says how many.
- **The words of a call** name the path or the command that it is about, how many tests failed, how many errors there are, how much changed, how far the plan is, and what went wrong.
- **The counts** are those of the usage at the end, also for `verify_change`. The total adds up what the messages cost, and says when the cost of one is not known.
- **Settings of the session.** The mode is sent when it is chosen and goes back when the service refuses it. When the answer to a change of the mode or of the limits does not come, or the service fails, the window says that the service may have it all the same, and shows what it has after the next reading, which comes with the connection that is made again, also while a run works. The limits are sent when all of them can be read, in the digits of any script. What another client changed appears, and what the user is writing stays. What another client changes while a change of the user is on its way stays as well, and settings that are read at that moment do not replace the choice of the user. The modes `acceptEdits`, `readOnly` and `autonomous` are offered only when the settings name them. A limit of the cost whose price is gone is named as the reason why no message is answered, and the user can choose another mode and take the limit back.
- **Prices** belong to the model that is named, are saved for it, and are refused before anything is saved when they cannot be read. They are found and replaced however the name of the model is written, and what another client changes in the settings while they are saved stays. A new price for the model that is shown leaves the model that another client chose meanwhile, and a price that the user wrote before he named the model is saved for this model. The settings say that the cost cannot be limited until the user enters the price of the model.
- **Folders.** A session that somebody used stays open when another folder is opened. One in which something was said shows its chat again when the user comes back, and the permission mode that he chose for a folder still holds there, also when he left it before the choice had arrived. A run that another client starts while the window leaves the folder goes on. Two folders whose paths differ only in their case have a conversation, a permission mode and limits each. A link to a folder leads to the session that is open on it, and whoever opened this session still decides whether the application closes it: its own one is closed when nobody used it, and the one of another client is left alone.

### Text and directions

- **Answers.** Headings, lists inside lists, quotes, code, tables, separators and the styles of words are read. A sign that can mean something else stays as it is, code is never read as anything else, and a line without an end takes no unusual time.
- **Differences** are numbered in the old and the new version, also those that Git writes.
- **Directions.** The letters of a paragraph decide its direction, without the code in it. A path or a sign beside a word of the other direction keeps its place.

## The window

- **The chat** shows the plan, the calls with what came of them, a changed file, a warning of the compiler, a test that failed, a denied call, and a request for approval with its difference, in the light and the dark theme and in a narrow window. The answer has its form, the status, the changed files, the cost and the usage stand below it, and the copy is what the model wrote. A Persian conversation reads from right to left, with its code from left to right, and the field for the message follows what the user writes.
- **What stays in sight.** The end of the conversation stays in sight unless the user reads further up, and a button leads back to it. What the user opens stays in its place. The two answers of a request stay in sight however long its change is, and the keyboard brings into sight what it reaches. How the agent asks, the limits and the cost are read in full however narrow the chat is.
- **The keyboard.** Enter sends the message, and Shift with Enter begins a new line.
- **A copy that fails.** When another program holds the clipboard, the application goes on, and the window says below the button, and in sight, that the answer was not copied. The words go when the user tries again, and stay away once the answer was copied.
- **Two messages of one conversation.** The application starts its service, takes the address of the simulator, a model, its prices and a key from the user, and tests the connection. The user sends a message, approves each of the two files that the agent wants to read, and sends a second message, whose request to the model holds the first one with its answer. The window shows what each message and the conversation cost.
- **A recorded run that needs no model** ends as the reference of the replays says, with its answer in the chat.
- **A change from the request to the file.** The window shows the difference before anything is written, the user approves it, and the file has this content. The user stops the run, chooses the automatic mode and sends the next message at once: its change is written without a question, and its difference is in the chat. The window asks before it closes while a run works, stays after a no, and closes after a yes.

## The evaluation

- **Scenarios of several messages.** The messages are sent one after the other into one session, the run ends with the first one that fails, and a check can look at the answer to each. A scenario that names a message that nobody sends, or a conversation of a kind of task that has none, is reported before anything runs. The two scenarios of D2 run with their sample answers, one of them with real builds and tests after each of its two changes. Its second message is English and its third one Persian, and two checks look whether each answer is in the language of its message.
- **Recordings of live runs.** A run with a model leaves a recording. The tests take a service that answers like a provider in place of the model, record it, and replay the recording: every request of the replay is the one of the live run, for the text form and the native form of the tool calls, and also when calls failed in between or the key was refused. A repetition starts a recording of its own.
- **The live round** ran these scenarios with a model. Its recordings replay without one: a conversation of questions with every run of the tests, directly and through the agent service, and all of them with the replays that are started by hand in CI. The [validation results](../../evaluation/validation/README.md) describe the round, and the [guide of M14](m14_live_model_validation.md) the replays.

## Pictures of the window

The tests of the window save pictures of it when `MTPR_DESKTOP_PICTURES` names a directory, as the [guide of D1](d1_desktop_shell.md#pictures-of-the-window) describes:

```bash
MTPR_DESKTOP_PICTURES=artifacts/desktop-pictures dotnet test tests/MTPR.Agent.Desktop.Tests
```

## What the tests do not establish

- **Real displays and input.** The tests draw the window without a display. The recorded conversation of three questions was also played once in the application on a display of Windows. Fonts, scaling, screen readers, and the way in which a real keyboard writes Persian are not tested, as in D1.
- **The clipboard of the system.** The tests copy into the clipboard of the headless platform, and into one that fails with the error of Windows. The copy was tried once by hand with the clipboard of Windows while another program held it.
- **How well a model remembers.** The tests establish what a model gets with every message. What it makes of it was seen in one live round with one model, and no more.
- **Other providers.** The digest and the native form are tested with the simulator for every protocol, and live only with the provider of the round.
