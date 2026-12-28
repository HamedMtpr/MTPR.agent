# D2 — Agent Chat UI: Coding

- [Back to index](index.md)

## Scope

D2 is the second step of the desktop application track. It turns a run into a conversation: the user sends a message, the agent answers it with a run that knows the messages before it, and the window shows every step of that run, the changes as differences, the output of builds and tests, and the difference that an approval approves. A session has a permission mode and limits of its own, with a manual and an automatic way to approve, and every live run of the evaluation leaves a recording that replays without a model. This guide describes how the code is built up and why. How the chat is used is described in the [operations guide](../operations/d2_agent_chat_ui.md), and what the tests establish in the [testing guide](../testing/d2_agent_chat_ui.md). Everything around the chat, such as the service that the application starts and the questions before it stops one, is described in the [guide of D1](d1_desktop_shell.md).

## Projects

D2 adds no project and no package. The conversation belongs to the agent and not to the window, so most of it lies below the application:

| Project | New in D2 |
|---|---|
| `src/MTPR.Agent.Core` | `Conversations/` with the conversation of several runs, the report of every tool call, approvals with their changes, the automatic permission mode |
| `src/MTPR.Agent.Hosting` | Messages as a kind of task, their place in the conversation, and the settings that a session has of its own |
| `src/MTPR.Agent.Service`, `src/MTPR.Agent.Client` | Both in the protocol, with what a client is told about tool calls, changes and results |
| `src/MTPR.Agent.Cli` | The command `message`, the settings of a session, and changes in the output |
| `src/MTPR.Agent.Presentation` | `Chat/` with the view models of the chat, and `Formatting/` with the text of an answer and the lines of a difference |
| `src/MTPR.Agent.Desktop` | The views of the chat |
| `tools/MTPR.Agent.Evaluation`, `tools/MTPR.Agent.ProviderSimulator` | Scenarios of several messages, recordings of live runs, and recorded native calls with the identifiers that the model gave them |

## The conversation

The loop of the agent runs one task per run, and it still does. A conversation is what joins the runs: `AgentRunner` takes an optional `IRunConversation`, asks it with which state a run starts, and gives it the state in which the run ended. A runner without one works as before.

- **`AgentConversation`** is the conversation as the host keeps it: the messages with their answers, and the state that the last run left. It lives in the memory of its session and is lost with it. The history on disk belongs to D3.
- **`RunConversation`** joins one run with it. The state of a run starts with everything that the user wrote and the agent answered, with every step of the run before it, and with the steps of older runs in short form.
- **What stays and what is shortened.** `Conversation.Keep` marks the messages of the user and the answers, which are never shortened. `ConversationCompactor.Condense` shortens the steps of the runs before the last one, whatever the length of the conversation is, because every step is sent again with every call of the model, and what the next message needs of an old file can be read again. The limit of the conversation, `MaxConversationCharacters`, works on top of it as in a single run. A conversation has 100,000 characters when the settings name no limit, because it grows without an end that a single task has.
- **The instructions are built again for every message**, because the permission mode can be another one than for the message before. When nothing changed they are the same text, so a provider that caches the start of a request finds it in its cache.
- **The digest.** A conversation goes on with a digest, which is the earlier messages and answers as text with the files that each run changed, in two cases. When another service, model or form of the tool calls answers from now on, the steps of the former one cannot be given to it: a native call has the identifiers of its provider, and what one provider answered is not sent to another one unasked. And when what stays in full takes more than three quarters of the limit, a run would have too little room for what it reads. The newest messages count most, so the oldest ones are left out first.
- **Notes of the agent program.** The model believes what it read before. So the message says when a file changed since then and not through the agent, and when the run before ended without an answer and left changes that nobody verified. `WorkspaceStateReader` finds such files: at the end of a run and before the next one it notes with Git what identifies the content of every file that differs from the commit. Both moments are compared with the commit of the first one, so that a commit of the user in between changes nothing by itself. When Git cannot say it, for instance because more than 2,000 files differ, the message has no note.
- **A run that ended early leaves a conversation that a provider accepts.** Every call has a result and every message has an answer, so `RunConversation` closes the calls that got none and writes down that the run ended here without an answer.
- **When a message is done.** `AnswerOrChangesCompletionCriteria` lets a message that changed no file end with its answer. As soon as a file changed, the criteria of a coding task hold: a build, the tests and the review. The criteria are those that the read-only mode used already, under a new name.
- **What the reviewer knows.** The review reads the changes that are not committed, whichever message asked for them, and knows nothing of the conversation. So the requirements that it checks are the message together with the earlier ones, in at most 8,000 characters, and they say that what the earlier ones asked for was dealt with.
- **The language of an answer** is the language of the message that it answers. The instructions say so, and `complete_task` says it again, because the answer to a message that changes code comes many steps after it.
- **What was verified stays verified.** The files of an earlier message stay among the changes until the user commits them. The tests of the next message can be those of another project, so the coverage evidence of the review accepts a file that an earlier message verified as long as it has exactly that content.

The context that a coding task retrieves for its start is retrieved for the first message of a conversation only. A later message finds what it needs with the tools.

## What the log tells about a tool call

Until D2 an event of a run was a sentence. A window that shows a difference, a compiler message or a failed test needs more than that, so the events that start and end a tool call carry a `ToolCallReport`: the tool, its arguments, its status, what the model was told, the changes of files, the messages of the compiler and what the tests came to. A step of `verify_change` names the call that it belongs to.

- **The tools report what they changed.** `ToolResult` carries the changes as `FileChange`, with the path, the kind of the change, the numbers of added and removed lines and the difference. The file tools know their change. For a command that can change any file, `ChangeTrackingTool` compares the workspace before and after it; it then knows which files changed and not how.
- **`ToolCallDetails` prepares the report.** The monitor of the run removes the secrets first, writes the characters that a screen hides visibly, and then shortens what is too long: 10,000 characters of a result, 20,000 of the differences of one call, 200 changes. Neither the tool nor the model receives this form.
- **What the model writes beside its calls** is an event of its own, `ModelCommented`. It often says why the agent does something, and the user would not see it otherwise.
- **A call in another form beside calls that the agent reads.** Since M14 a reply that holds nothing but a call in the form of another protocol is answered with how a tool is called. The live round of D2 showed replies that hold both: the agent executed the calls that it could read, nobody heard of the other one, and its markup was shown as the words of the model. `ToolCallAttempt` now finds it there as well. The model is told with the results of the others that this call was not executed, and the comment ends where the call begins.

## Approvals that show what they approve

- **A request carries the changes.** `IApprovalService` has an overload with the changes that the call would make. The file tools describe their change before they write: the difference of `write_file`, `edit_file`, `delete_file` and `update_package`, and the two paths of `move_file`. A file that is no text or too large for a comparison is named without a difference. A host that implements only the method of before is still asked, without the changes.
- **A yes holds for exactly this content.** Between the question and the answer the user can save the same file in an editor. So a tool that replaces or deletes a content keeps what identifies it, `ContentIdentity`, and changes the file only when the file still has it. Otherwise the call changes nothing, and tells the model to read the file again.
- **Nothing is hidden.** `VisibleText` writes control characters, and those that a screen does not show or that turn the direction of a text, as `<U+202E>`. With them a path or a command can look like another one and get a yes that was not meant for it. The joiners and the direction marks that Persian and Arabic text needs stay. A difference that is cut says how many lines of it are missing.

## The automatic mode

`PermissionMode.Automatic` lets the agent do what every change of code needs and asks before anything else. `ToolAccessCatalog.IsRoutine` names what runs without asking: `write_file`, `edit_file`, `build_project`, `run_tests` and `evaluate_project`. It is a list of what is allowed and not of what is risky, so a tool that the agent gets later asks until somebody decided about it. Deleting and moving a file, `update_package`, every Git call that changes something and `run_command` ask. The rules of the settings are read first, as in every mode, and a policy such as the one that keeps the agent inside its workspace holds whatever the mode says. No file tool writes below `.git` in any mode, because a hook that is written there would run with the next Git call. This has to hold for every name of the directory, because this mode asks nobody before it writes. Until D2 a link in the workspace that leads there, and the names that Windows has for the streams of a directory, passed the check: `ToolAccessCatalog.SubjectsOf` now names the place behind a link beside the path of the call, and `WorkspacePathPolicy` refuses the name of a stream. The guide of M12 describes both under [Workspace confinement](m12_production_readiness.md#workspace-confinement). The same place describes the settings that keep Git from starting what the agent could have written as a file outside of `.git`, because reading a repository asks nobody either. And `run_tests` refuses a filter that would set other options of the build, so that running the tests stays all that it does.

The names of the modes in the settings are those of M12 with `automatic` added. The window calls the mode `default` *Manual*.

## The host, the service and the protocol

- **`SessionTask.Message`** is a kind of task beside the coding tasks, the engineering tasks and the workflows. `Session` keeps the conversation and gives each message its place in it, `ConversationMessage`. A message can start a new conversation, and an engineering task between two messages leaves the conversation as it is. One session runs one task at a time, so two clients cannot send two messages into one conversation at the same moment: the second one gets `409`.
- **The service of a message.** The host names which service answers, and the agent service gives the name and the address of the provider, `RunModel`. That is what tells the conversation that another provider answers from now on.
- **Settings of a session.** `Session.ChangeSettings` takes a permission mode and limits in the form of a configuration file and refuses everything else, because the model, the prices and the provider are shared by the sessions of a service. They count from the next run on and end with the session. A limit of the cost is refused at once when the price of the model is not known, where a run would refuse to start later. This holds for the change that sets the limit and for no other one: the price can be gone since then, for instance because another model was chosen, and that must not keep the user from choosing another permission mode. The settings then name the problem, which `AgentConfiguration.CostLimitProblem` words. `ChangeSettings` replaces what the session has of its own, and `UpdateSettings` changes single settings in it with `ConfigurationPatch`. The session reads the settings before the change and keeps the new ones under one lock, so two clients that change different settings at the same moment do not undo each other.
- **One folder, one conversation.** The conversation, the permission mode and the limits belong to the session of a workspace, so a folder that is taken for another one would get all three of that one. The window and the console client therefore compare no paths. They join the session of a folder, and the host finds it, as the [guide of M15](m15_agent_service.md#the-session-host) describes.
- **Leaving a folder.** The window gives up the session of a folder when the user opens another one, and the host closes it only when nobody used it, in one step with the decision. So a run that another client starts at that moment goes on, and its conversation stays. A permission mode and limits of its own count as a use as well, because they end with the session: a user who chose *Manual* for a folder would otherwise come back to the mode of the service, which can be the automatic one.
- **The protocol** carries all of it as additions within version 1: the kind of task `message`, the place of a message, the report of a call, the changes of an approval, the changed files of a result, the commands for the settings of a session, `PATCH` for changes of single settings, `join` and `GET /v1/workspace` for the session of a folder, and `release` for a session that its client does not need any more. A client of D1 works with a service of D2. The [protocol reference](../protocol/agent_service_v1.md) describes the forms.
- **The console client** sends messages with `message`, shows the changes of an approval below its question, and changes the settings of a session with `settings --session`.

## The view models of the chat

`RunViewModel` of D1 showed one run as a list of lines. `ChatViewModel` takes its place. It follows the same way: the events of the session are the only source of what is shown, and a command sends its request and changes nothing else. So a chat that is opened again shows all of it again, and what another client sends into the session appears as well.

- **`ChatViewModel`** holds the turns, the requests for approval that wait, the counts of the run that works, and what the conversation came to so far. It keeps the last 100 messages.
- **`TurnViewModel`** is one message with everything up to its answer. Its steps are of three kinds: a call, `ToolCallViewModel`, what the model wrote between its calls, `CommentStep`, and a notice such as a retry or a warning, `NoticeStep`. The steps of a message close when the next one starts, and its answer stays. It keeps the last 500 steps.
- **`ToolCallViewModel`** says in one line what the call is about and what came of it: `ToolCallSubject` finds the path or the command in the arguments, and `ToolCallNote` words the result, such as `1 of 6 tests failed` or `+1 -1`. The details are built only when somebody opens the call, because a long run has hundreds. A call opens by itself when it changed files, or when it has errors of the compiler or failed tests, and a plan is open from its start. The calls of `verify_change` lie below their call, and the decision about an approval stands at the call that asked.
- **`SessionSettingsViewModel` and `PermissionChoice`** hold the permission mode and the limits. A choice of the mode is sent at once, and the limits when the user saves them. A change names only what the user changed, so what another client set in the same session stays. A mode that the settings name and the window does not offer, such as `readOnly`, appears as a further choice, so that the window never shows another mode than the one that holds.
- **`SettingsViewModel`** has the prices of the model, because the cost of a message and a limit of the cost need them. They belong to the model that is named, so another model shows its own prices. A price takes the place of the one that the same model has under another spelling of its name, because the agent does not tell the two apart.
- **`RequestSequence`** sends the requests of a connection that depend on each other one after the other, in the order in which the user asked for them: what reads the settings, what changes them, and the messages, whose runs work with them. Requests that are on their way at the same time reach the service in any order, so a message that was sent right after the choice of *Manual* could otherwise start a run that still works in the automatic mode. When the service did not take a change before the message, the message is not sent either: it stays in its field, and the chat says why. A refusal that the user could read before sending does not count, and a chat that left the session meanwhile sends nothing. The stop of a run and the answer to a request for approval wait for nothing. The shell makes one sequence for each connection, and the chat, the settings of the session and the settings of the service share it.

### Answers, differences and directions

- **`FormattedText`** reads the few forms of Markdown that models write in their answers: headings, lists, quotes, code, tables, separators, bold text and code in a line. `BlockReader` splits the text into blocks and `SpanReader` a line into its parts. Everything else stays as the model wrote it. Nothing of an answer is opened, loaded or run: a link is text.
- **`DifferenceText`** turns a difference into lines with their numbers in the old and the new file.
- **`ReadingDirection`** decides for every paragraph by the letters outside of its code: it is read from right to left when at least three in ten of them belong to such a script. The first letter would not say it, because a Persian sentence about code often begins with a Latin name. An answer as a whole stands on the side of its language, with every paragraph in it, and code, paths and differences are read from left to right. The signs around a word in the other direction keep their place.

A library for Markdown would have brought more than the chat needs, HTML and pictures among it, and a new package. The highlighting of code needs one and is a part of D3.

## The views

The views hold no decision, as in D1. `ChatView` puts the turns, the approvals and the field for the message together, and its code does what only a view can: it keeps the end of the conversation in sight as long as the user has not scrolled up, sends with Enter, and gives the approvals no more than a bit over half of the height, so that a long difference scrolls and the two answers stay in sight. `FormattedTextView` builds the controls of an answer in code, because a table and the parts of a line have no fixed number. `TurnView` copies an answer, and says below the button when the clipboard did not take it: another program can hold the clipboard, and an error that no view catches ends the application. The colours lie in `App.axaml` for the light and the dark theme.

## The evaluation

- **Scenarios of several messages.** A scenario of a coding task can have `followUps`, which are sent one after the other into the same session. The run ends with the first message that does not succeed, and the check `answer` can look at the answer to one message.
- **Live runs leave a recording.** Until D2 only the simulator recorded, so the live runs of M15 to M17 were paid for once and looked at once. `ServiceModelSource` now puts `RecordingLanguageModel` around the provider, which writes down every request and its answer in the format of the simulator. A run costs the same with and without it. The key is never part of a request that it sees.
- **Native calls in a recording.** `NativeCalls` of the simulator gives a recorded call back with the identifier that the model gave it, and arguments that are no JSON as the text that they were. A replay then leads the agent through the same refusal as the live run.

The [guide of M14](m14_live_model_validation.md) describes the runner, and the [operations guide of M14](../operations/m14_live_model_validation.md) its commands.

## Coverage

The coverage gate requires 100% of the lines and branches of every assembly that decides something. The presentation is covered without a window. The desktop assembly holds the views and is left out of the measurement as in D1; the tests on the headless platform open the window, click, type and read what it shows.

## Decisions

- **The conversation is a part of the agent**, so that the console client, the window and a later UI in the browser have the same one, and the loop stays as it is.
- **The host keeps the conversation and the client shows it.** The client never sends the history, so nothing that a client says can change what was said before.
- **The last message stays complete, and older ones in short form.** What the user refers to is most often the last answer. Keeping every step would send all of it again with every call.
- **A digest and no translation** when another model answers. The answers and the changes are what the next message builds on, and the steps can be taken again.
- **A yes belongs to a content and not to a file**, so that no approval covers something that the user has not seen.
- **Automatic is a list of what is allowed.** Whatever nobody thought of asks.
- **What the user chose before a message holds for that message.** A message waits until the service has the settings, and is kept back when the service did not take them: sending a message again costs less than a run with a permission that was taken back.
- **A client sends what its user changed, and the service puts the changes together.** Only the service sees the changes of all clients in their order, so a client that reads all settings and sends them back can always overwrite what came in between.
- **The limits hold for one message.** An answer is what the user waits for and pays for. The cost of the whole conversation is shown beside the field for the message.
- **Markdown is read by the application**, in the few forms that an answer has.
