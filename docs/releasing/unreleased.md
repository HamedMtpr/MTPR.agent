# Unreleased

- [Back to index](index.md)

## D2 — Agent Chat UI

### Added

- Conversations. A message of the user continues the messages before it: the run that answers it starts with everything that the user wrote and the agent answered, with every step of the last message, and with the older steps in short form. `AgentConversation` keeps a conversation, `RunConversation` joins one run with it, and `AgentRunner` takes an `IRunConversation`; a runner without one works as before. After a change of the service, of the model or of the form of the tool calls, and when what stays in full takes more than three quarters of the limit, the conversation goes on with a digest of what was said, reported as `ConversationDigested`. The message tells the model which files changed since the last one and not through the agent, found with Git and reported as `WorkspaceChanged`, and that the run before ended without an answer and left changes that nobody verified.
- `SessionTask.Message`, a kind of task that answers a message in the conversation of its session, with the place of the message, `ConversationMessage`. In the protocol it is the kind `message`, with `newConversation` for a message that starts another conversation, and `conversation` and `message` in what the service says about a task. `TaskRequest.Message` of the client library sends one, and the console client has the command `message <text>` with `--conversation <current|new>`.
- The chat of the desktop application, in place of the view of one run. Every message stands with its answer, its status, the files it changed, its usage and its cost, and with the steps that led to the answer: the calls with what came of them, what the model wrote between them, the plan, denials, retries and warnings. A call opens to its difference, the messages of the compiler, the tests that failed, its output and its arguments. An answer is copied as the model wrote it, and the window says when another program holds the clipboard. The simple forms of Markdown in an answer are shown as what they mean, and a paragraph in Persian, Arabic or Hebrew reads from right to left with its code from left to right. The chat of a session that is opened again is complete, and shows what other clients do in it.
- What a tool call did, in the log of a run and in the protocol: `AgentEvent.Call`, a `ToolCallReport` with the arguments, the status, the result, the changes of files as `FileChange` with their differences, the messages of the compiler and the sum of the tests, `TestSummary`; in the client library `ToolCallInfo`, `ChangeInfo`, `DiagnosticInfo`, `TestsInfo` and `FailedTestInfo`. A command that can change any file leaves the names of the files that it changed. `ResultInfo.ChangedFiles` names those of the whole run, and the event `ModelCommented` holds what the model writes beside its calls.
- Approvals that show what they approve. A request for `write_file`, `edit_file`, `delete_file`, `move_file` or `update_package` carries its changes, `ApprovalRequest.Changes`, and `ApprovalInfo.Changes` in the protocol, and the application and the console client show them. A yes holds for exactly this content: a file that changed while the request waited stays as it is, and the agent reads it again. A call that would change nothing asks nobody. `IApprovalService` has an overload with the changes, and a host that implements only the method of before is still asked.
- The permission mode `automatic`, in the application *Automatic* beside *Manual*: the agent writes and edits files, builds, tests and evaluates a project without asking, and asks before it deletes or moves a file, updates a package, changes the repository with Git or runs a command. `ToolAccessCatalog.IsRoutine` names what runs without asking; everything else asks. The rules of the settings count before the mode.
- Settings of one session: `Session.ChangeSettings` takes a permission mode and limits, which hold from its next run on and as long as the session, `Session.UpdateSettings` changes single ones of them, and `Session.OwnSettings` has them. In the protocol they are `GET`, `PUT` and `PATCH /v1/sessions/{session}/settings`, in the client library `GetSessionSettingsAsync`, `ChangeSessionSettingsAsync` and `UpdateSessionSettingsAsync`, in the console client `settings --session <session>`, and in the application the choice **Approval** and the window **Limits**.
- Changes of single settings of the service: `PATCH /v1/settings`, in the client library `UpdateSettingsAsync`. As for a session, the service changes what the request names and leaves everything else as it is, also what another client changed a moment before. The changes have the form of a JSON Merge Patch, which `ConfigurationPatch` applies. `PUT /v1/settings` replaces the changes as a whole, as before.
- The key of a provider has a command of its own: `PUT /v1/service/providers/{provider}/key`, in the client library `ChangeKeyAsync` with a `KeyRequest`. It sets, replaces or removes the key, or names the environment variable that holds it, and leaves the provider that the runs call and its address as they are. `PUT /v1/service/provider` chooses a provider with its address and its key, as before.
- A revision for the key of the provider, `keyRevision` in what the service says about itself and in what the check of the connection says, `ServiceInfo.KeyRevision` and `CheckInfo.KeyRevision` in the client library. Every other key has another one, so a client learns that somebody replaced the key. The service chooses it at random, so it says nothing about the key itself.
- The session of a workspace, found by the service. A request that opens a session can ask with `join` for the one that is open on the workspace, in one step with the opening, and `GET /v1/workspace?path=<path>` finds it. In the client library they are `JoinSessionAsync` and `FindSessionAsync`, and in the host `SessionHost.OpenOrJoin` and `SessionHost.FindByWorkspace`. The application and the console client use them and compare no paths any more.
- The release of a session. A client that opened a session and does not need it any more gives it up with `POST /v1/sessions/{session}/release`, and the service closes it only when nobody used it: no run was started in it, and it has no permission mode and no limits of its own. The answer says whether it is closed, `ReleaseInfo` in the client library, whose method is `ReleaseSessionAsync`; in the host it is `SessionHost.Release`. `DELETE`, `CloseSessionAsync` and the command `close` of the console client close a session whoever uses it, as before.
- `SessionInfo.WasDecided` in the client library. A client that comes to a session later reads its events from the start, and the method tells from what the service said about the session whether a request for approval among them was decided by then.
- The prices of the model in the settings of the application, so that it shows what a message and a conversation cost, and a limit of the cost can be set.
- Conversations in the evaluation: `followUps` in a scenario of a coding task are sent one after the other into the same session, and `message` in the check `answer` names the message whose answer it looks at. The scenarios `conversation-questions` and `conversation-changes`, with their samples.
- Recordings of live runs: every run of the evaluation with a model leaves a recording in the format of the simulator, which replays without a model. `RecordingLanguageModel` writes down the requests and the answers, and never a key.

### Changed

- `ChatViewModel`, `TurnViewModel`, `ToolCallViewModel` and the other view models of `MTPR.Agent.Presentation.Chat` replace `RunViewModel` and its lines, and the application opens another folder without closing a session in which something was said, or for which somebody chose a permission mode or limits.
- A conversation of several messages has a limit of 100,000 characters when the settings name none, `AgentOptions.DefaultMaxConversationCharacters`. A single run has no limit then, as before.
- `ReadOnlyCompletionCriteria` is now `AnswerOrChangesCompletionCriteria`, because a message that changed nothing ends by the same rule as a task of the read-only mode.
- The instructions of the agent and `complete_task` ask for the final answer in the language of the message that it answers. Until now they asked for the language of the user, which a model had to guess.
- A question for approval shows control characters, and those that hide or turn a text, as `<U+202E>`, holds no secret of the settings, and shows up to 10,000 characters of the arguments, where 500 were shown.
- `AgentConfigurationLoader.Load` takes the settings of a session in addition to the files and the environment, and says that the settings, and not a file, cannot be read when their JSON is not valid.
- What the test of a connection found is brought into sight in the settings of the application, which are longer than its smallest window.
- The simulator gives the native calls of a recording back with the identifiers that the model gave them, and with arguments that cannot be read as they were.
- The agent service writes `settings.json` in its data directory with the first change of a client. Until now it wrote an empty one at its start.
- `build_project` and `run_tests` name the project by the path that the file system keeps, however the call wrote it: in the question for approval, in the command and in the evidence.
- The tools that take a path to narrow them, the dependency graph and the architecture overview follow the file system in the case of a letter. A reference to a project in another case than its file is listed as missing where the file system does not find the file, as MSBuild does not find it either.

### Fixed

- The protection of the data of Git, and the rules of the permissions, hold for every name that a call has for a place. Since M12 no file tool writes below a `.git` directory, but a link inside the workspace that leads there and, on Windows, the name of a stream such as `.git::$INDEX_ALLOCATION` got past this check, and a rule that denies `secrets/**` did not hold for a link that leads there. A rule is now compared with the path of a call and with the place behind a link on its way, every file tool refuses a path that names a stream, and a search that starts at a link names the files by their own place.
- On Linux and macOS a link no longer leads a file tool out of the workspace when its target steps back behind another link. Since M12 a link to `shared/../notes.txt` counted as a link to the `notes.txt` of the workspace, also where `shared` is a link that leads out of it and the system reads the file beside that place. The links are now followed one after the other, as the system does it. Links that lead in a circle and make the path longer with every step are refused with this reason; the agent followed them without an end before.
- The links of a workspace on a share of Windows are followed to the places that they lead to. .NET cuts the start off the name of such a place, so since M12 the name counted from the current directory. A link that stays inside the workspace was refused, and one that leads out of it was accepted when the agent was started inside the workspace, or when the workspace itself lies behind a link that leads out of its share.
- A directory next to the workspace whose name differs from it only in the case of a letter lies outside of the workspace where the file system keeps both. Since M2 it counted as the workspace itself on Windows and macOS, so a file tool reached the files in it.
- A permission rule for a directory holds for a build, a test run and a verification however their target is written. MSBuild reads a backslash in a target as a separator on every system, and the agent read it so on Windows only. So since M12 a rule that denies `legacy/**` did not hold on Linux and macOS for the target `src\..\legacy\App.csproj`. The agent now reads a target as MSBuild does, and refuses one that leads out of the workspace this way.
- A path of more than 32,767 characters that a model names no longer ends the run on Windows. Since M12 the check of the permissions failed on it. Now the call fails, and the model reads the reason.
- `run_tests` refuses a filter that holds a double quote or starts with `@` or a hyphen. The command line of .NET passes a filter on to the build, so since M11 such a filter could set other properties of the build and run any command with them, also where the permissions let the tests run without a question.
- Reading the state of a repository starts nothing that the agent could have written as a file. Files in the root of a workspace that look like the inside of a repository are not used as one, and `git status` and `git diff` run no hook. Until now a workspace without a repository of its own was read with the configuration that lay there, and a repository that keeps its hooks in the working tree ran them, which can both name programs.
- `run_tests` deletes the result files of a run when the run is over. Since M7 they stayed among the temporary files of the user, tens of megabytes for every run of a large solution.
- `write_file` keeps the byte order mark and the line endings of a file that it replaces. A model writes line feeds, so since M2 a file with Windows line endings lost them when the agent wrote it, also when the text was the same.
- What a command changed is found also while an editor holds files of the workspace open; the directories `.vs` and `.idea` are left out.
- A change of the settings of the service no longer fails on Windows when a run starts or another client reads the settings at that moment. `ISessionSettings.Read` reads them, and the service lets the reading and the change take turns.
- Two folders whose paths differ only in the case of a letter have a session each where the file system tells them apart, as Linux usually does. Since M15 the service and its clients compared the paths without regard to case, so whoever opened the second folder got the session of the first one, with its conversation, its permission mode and its limits. `DirectoryIdentity` asks the file system instead, so every path of a folder leads to its one session, also one through a link.
- A workspace whose link leads nowhere is not opened, and the reason names the target of the link. Since M15 a session opened on it on Windows, where a link to a directory counts as one also when its target is gone.
- A path that no file can have, such as one with the character NUL, is answered with `400` and a reason. Since M15 the service failed on it with `500`.
- The build and the tests of one project are one target, however its path is written. Since M5 the completion of a task compared the texts of the two calls, so after a build of `./App.csproj` and a test run of `App.csproj` it asked for a run that had been made. `build_project` and `run_tests` now find the project before the command runs and record its path as the file system keeps it. One rule compares targets and changed files, for the completion, for the tests before the first change and for `verify_change`.
- Two projects whose paths differ only in the case of a letter are two targets where the file system keeps both, as Linux usually does. Since M11 the tests of the one could stand for the tests that a refactoring, a migration or a dependency upgrade of the other one has to keep. The same held for a changed file and the project that a build verifies since M5, for the coverage of a changed file in a review on Windows and macOS since M7, and for the projects of the dependency graph and of the architecture overview since M10. Where nobody can say whether two paths are one, they are two, and the agent is asked to test once more.
- A source from outside of the workspace belongs to no project of the workspace. Since M11 a target that compiles one could verify the changes of a project in the root of the workspace that it does not build, and a source on another drive ended the check of the completion with an error.
- A bug counts as fixed only when the test that failed passes, and not another test of its name. Since M11 the completion of a bug fix and of a regression fix, and the description of the pull request, compared the names that the test runner shows, and several tests can share one: xUnit cuts a long argument off after 50 characters, two methods can have one display name, and MSTest and NUnit leave out the class. So the row of a theory that had reproduced the bug could be removed, and another row with its name stood for the fix. `TestIdentity` now says which test a result belongs to, by its assembly, its method, its name and its case. `TestRunRecord.FailedIdentities`, `CodingSession.PassedIdentities` and the checkpoint keep it, and a result that the report does not tell apart from another one proves nothing. The checkpoint of an earlier version has only the names of its failed tests, so a bug fix that continues from one is asked to reproduce the bug once more.
- A bug counts as fixed only when its test passes after it failed, and not when it had passed before. Since M11 the completion of a bug fix and of a regression fix, and the description of the pull request, looked for the tests that failed during the task among those that passed in the latest run of every test, and did not ask which came first. A filtered run does not replace the run of every test. So a test that passed among all the others and then failed alone counted as fixed, and the description said that it passes now. The order of the runs decides now, also after a task was continued from its checkpoint: a test fails, the task changes the content of a file, and the same test passes in a run of every test that no failure follows. A test that fails and then passes with the same code shows no fix, because its result depends on something else. A file that was written again with the text that it had, and a change that was taken back, leave the same code, also when the test had failed with this change as well. The reason tells the agent which of the steps is missing. The description names the tests that failed after every test had passed and, apart from those that were fixed, the tests that failed and passed with the same code. A test that fails in a filtered run discards a description that was prepared before.
- A call is a change of the task only when a file has another content after it. Since M5 a call that names a file was one whatever it left behind: when it wrote the text that was there already, when it failed without writing anything, and when it named a directory. So it took the evidence of the build, the tests and the review from the task and asked the user to approve a change that was none. `ChangeTrackingTool` now compares the content of the files before and after a call, whatever the call says about itself, and a content that cannot be read counts as changed. `write_file` and `edit_file` write nothing and ask nobody when the text stays as it is, and say so. Every file tool refuses a directory before it asks, and a move or an upgrade of a package that changed no file keeps the evidence as well.
- What MSBuild or another program writes while the completion asks MSBuild which files a project compiles is no change of the task. Since M5 it was recorded as one, so a file that the user saved at that moment stood among the files that the agent changed. The results are discarded as before, because the workspace can be another one.
- A dependency upgrade that was taken back is none. Since M11 the completion asked only whether `update_package` had changed a version, so a task that put the old version back was complete without an upgrade. Now the files that define the versions have to have another content than before the task, and the description of the pull request no longer names an upgrade that was taken back.
- `update_package` changes a version that is the value of an MSBuild property, such as `$(SerilogVersion)`, where the property is set. Since M11 it left such a version alone, and a version that another tool changes is no recorded upgrade, so a dependency upgrade could not be completed in a workspace that writes its versions this way. Every package with the same property is upgraded with it, and the question to the user, the result and the record name all of them.
- The description of a pull request names what failed in another run with the same code. The latest run of every test replaces the one before it, also when it tested another project, so since M11 the failures of the first project were missing in the description.
- A rule of the permissions also holds for the files that `update_package` finds by itself. Since M12 a rule that denies `Directory.Packages.props`, or that asks for it, held only for a call that named this file. So an upgrade that names nothing but the package changed it without a word when the mode allowed the call. The rule now decides before the first file is written, and the model reads which rule describes which file.
- A review takes a changed file such as `Order.CS` for a source file. The case of the extension has no meaning to a compiler, but since M7 the review compared it, so such a file needed no coverage and the checks of source files passed over it, although the completion took it for a source.
- The review of a task no longer stays incomplete because Git converts line endings. With `core.autocrlf`, which Git for Windows turns on, Git writes a warning about a file whose line endings it will convert, and since M7 the review read the warning as a part of the changes. For a file that has its committed content again Git writes it only once. So the two captures of the changes differed, and the review said that the changes were modified while it read them. The warnings about other files stood among the changes that the reviewer judges. The review now asks Git for the changes without them.
- The Git tool finds a file also by a path in another case, where the file system finds it so. Git compares the letters, so since M2 it found nothing, and `git diff` and `git add` did not say so.
- `find_symbols`, `find_references`, `find_untested_code`, `list_packages` and `update_package` take a path with a separator at its end, such as `src/`. Since M10 the first of them found nothing below such a path, and since M11 the others.
- A run that the user starts in the application right after saving the settings works with them. Since D1 the settings and the start of the run were on their way to the service at the same time, so the run could work with the provider or the model of before. A message now waits until the service has every change before it, also the permission mode and the limits of its session, and is not sent when the service does not take or does not confirm one.
- A run that another client starts at the moment at which the user opens another folder in the application goes on. Since D1 the application asked the service first whether the session of the folder before was used, and closed it with a second request. A run that started between the two ended as cancelled, and its conversation was lost. The application now gives the session up, and the service decides in one step with the closing.
- Saving the settings in the application no longer undoes what another client changed since the window read them. Since D1 every saving sent the provider, its address and the model back as the window showed them, also when the user had changed none of them, and replaced the other changes of the settings with those that it had read a moment before. Removing the key sent the provider and its address as well. The application now sends only what the user changed, a saving without a change changes nothing, and the window says when the provider, its address or the model was changed elsewhere.
- What the test of a connection found goes when another client replaces the key of the provider. Since D1 the service said only whether it has a key, so the application kept the finding about the key of before and showed it as the one of the new key. A test during which another client changes the provider, its address, the model or the key shows no result any more and says why.
- What the user writes in the settings of the application is not lost without a word. Since D1 the answer of the service replaced what the form showed, so a price or a key that the user wrote while the settings were saved was gone, and the window only said that they are saved. The same held while they were read. Now the form takes nothing until the answer is there, a saving sends what stood in it when the user asked for it, and the settings cannot be closed meanwhile, so a refusal is seen. While a model takes its time to answer a test, the user goes on writing. What he did not save also stays when the application connects again, to the same service or to the next one, and removing the key leaves a key or a variable that he entered for the place of the removed one.
- A saving of the settings in the application that does not come to its end says which part of it counts. Since D1 the application named only what the service refused, so the user did not see that the new provider and its key were saved already and the model and its prices were not, and a saving whose answer was lost looked like one that changed nothing. When only the reading after a saving failed, the next saving sent the model and its price once more, in the place of what another client had chosen meanwhile, and a message that waited for the saving was not sent. Now everything that the service confirms counts as saved at once, the window names what is saved, what is not, and what nobody knows, and the next saving sends only what the service does not have.
- A change of the permission mode or the limits, and the removal of a key, no longer look refused when only their answer is missing. The application says that the service may have made the change all the same, and reads the settings of a session again when it connects again, also while a run works in it.
- A choice of the provider that the disk does not take changes nothing. Since D1 the service wrote it over the file with the choice before, so a full disk, or the end of the service at that moment, could destroy both, and the next service called `gapgpt` without a word. The service now writes the new file first and then puts it in the place of the old one, and names the file and the reason when it cannot. It does the same for a change of the settings, where it answered with `500` and without a reason.
- Changes of the settings that the service cannot read, because their file is damaged or another program holds it, are answered with `400` and the reason. Since M15 the answer was `500` without a reason. An update leaves such a file as it is, and a replacement takes its place.
- A key that the service of a provider repeats when it refuses it stays out of everything that the agent shows, sends and keeps. Since M14 a failed model call says what the service said, so the outcome of the run held the key, and with it the memory and the checkpoint of the task. In a conversation the next message told it to the provider, also when the user had chosen another one meanwhile. And since D1 the check of the connection showed the key when a client replaced or removed it before the answer came. Every provider now removes the key of its request from what its service says, and `LanguageModelException.FromResponseAsync` takes the key for it. Files that earlier runs wrote stay as they are, so a key that a service repeated is better replaced.
- The application stays with the folder that the user chose last. Since D1 a folder that the service found late, for instance on a slow network drive, took the place of the one that the user had opened meanwhile, also when a run worked there or waited for his approval, and a session that nobody needed could stay open in the service. A run that starts while another folder is on its way now keeps its folder in the window, which says that the other one was not opened. And a folder that a lost service finds at the last moment no longer makes the application close an unused session of another client that has the same number in the next service.
- The application knows from the first moment on that a run works in the session that it opens or comes back to. Since D1 it learned this from the events of the session, which begin with its first run. Until it had read the start of the run, the window offered to send another task and to open another folder, and no way to stop the run. Earlier runs made it look busy and idle in turn, and the end of one of them offered to send a second task while the first one was on its way. Now the application takes the run that works from what the service says about the session, and the events of earlier runs only build the chat.
- Nobody is asked any more about a request for approval that was decided before he came. Since D1 the application showed such a request as one that waits, until it had read the decision. Since M15 the command `attach` of the console client asked about it, so the line that the user wrote for the request that did wait could be lost, and with `--approve` it sent an answer that the service refused. Both now show how it was decided and ask only about a request that still waits.
- **Browse…** in the application says why the folder is not opened when another client started a run while the user looked for it. Since D1 nothing happened then.
- A stop that fails is reported only for the run that it was for. Since D1 the application said it about the run that worked by then, also when it was the next one or one in another folder.
- What the service says about a session is right also at the moment at which a run starts or ends. Since M15 `activeRun` could name a run that had its result already, or none while one worked, and a run could be `running` and have a result. A run that has a result now lets the next one start at once, which was refused with `409` for a moment before.
- A variable that holds no key any more no longer keeps every other setting of the application from being saved. Since D1 the window sent the name of the variable with every saving, and the service refused it.
- The settings of the application show the address and the variable of the service again when the user chooses another provider and comes back. Since D1 they showed the address that the provider has by default, which the next saving set.
- Settings that name a model in two spellings, such as `Model` and `model` among the prices, no longer make the settings of the application fail. The names of settings keep the case of their letters in the protocol, as in a file, and the application finds and replaces a price however the name is written. Settings in which a name comes twice are answered with `400` and a reason; the service failed on them before.
- A run whose audit log cannot be written any more ends as failed, and its session takes the next task. Since M15 such a run never ended when its log could not be closed either, for instance on a full disk: the session stayed busy, and closing it waited for ever.
- A run whose audit log lacks an entry has not succeeded, whatever it reached. Since M12 a tool answered for an entry that is written after its step, such as the one of a command, as for a failure of its own, so the run went on and could succeed without a word about the missing entry. Now no further step starts, and the outcome names the first entry that is missing and the reason, which `IAuditLog.Failure` and `IRunMonitor.AuditFailure` tell.
- An entry that the disk refused is not written to the audit log later, and what a failed write left of it does not stay: the next entry takes its place, or the closing of the log takes it away. Since M12 such an entry was written together with the next one or when the log was closed, so the log named a step that the agent did not take, and two entries with one number broke its chain.
- A run does not start when its audit log cannot be opened or written, and the answer names the directory or the file and the reason. Since M15 the service answered with `500` and without a reason, and a log that did not take its first entry stayed open.
- A run that is refused before it starts leaves no audit log, and its reason comes without the name of a parameter. Since M15 an empty file stayed, and the message ended with `(Parameter 'options')`.
- The settings of the service say why no run starts when they limit the cost of a model without a price. Since M15 only the start of a run said so.
- A reply of the model that holds a call in another form beside calls that the agent reads no longer loses that call in silence: the model is told that it was not executed, and its markup is not shown as the words of the model.
- `--all --replay <directory>` of the evaluation runs the scenarios that the directory holds recordings of, and names the others. It ran every scenario of the catalog before, and those without a recording failed.

### Validated with a real model

- One round of conversations of three messages, with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, passed 6 of 6 runs: two of questions and four that change the code twice, with 135 model calls without a retry, 1.2 million tokens and 0.28 USD at the prices of the round. A message that names neither the method nor the zone was answered from the messages before it with one model call, and a message that corrects a limit changed the one that was meant. Two weaknesses came to light and are corrected: a model that answered English messages in Chinese, and a call in another form that was dropped in silence.
- Four of these runs are kept as recordings under `evaluation/validation/conversations` and replay without a model, directly and through the service. They belong to the reference of the workflow Replay, which now has 34 runs, and the recordings of the rounds of M14 replay with the outcomes of before on the agent of D2.

### Known limitations

- A conversation lives as long as its session in the service, and is lost when the service stops. The history on disk is D3.
- The sessions of the application have no documentation and no memory of the workspace, and the limits of a session hold for one message and not for a conversation.
- A review sees everything that is not committed, also what the user changed. What an earlier message verified is not tested again when the tests of a later message are those of another project.
- The automatic permission mode trusts the code whose build and tests it runs, also the code that the agent wrote just before, and overwrites the text of files also when they were never committed. The chat shows every difference.
- What another client changes in the settings, the approval or the limits appears in the window when it reads them again. A message works with what the service has. When two clients change the same setting, the last change counts.
- What the user changed in the settings and did not save goes when he closes them, and limits that he wrote and did not apply go when he opens another folder and when the connection is lost.
- Saving the settings of the application is no transaction: the provider with its key and the model with its prices are two requests, so the service can take the first and refuse the second. The window says which part is saved, and takes nothing back.
- `update_package` reads the files and does not evaluate them. A version that only contains a property, such as `$(Major).0.1`, is left alone, and a property is changed at every place that sets it, whatever its condition.
- The round measured one model in the text protocol. The [roadmap](../planning/project_roadmap.md) lists every accepted limitation of D2.

## D1 — Desktop Shell and Live Run

### Added

- The desktop application `MTPR.Agent.Desktop`, on Avalonia, for Windows, macOS and Linux: a window on the agent service that contains no agent. It opens the folder of a repository as a workspace of the service, runs a coding task in it and stops it, shows live what the run does, with the counts of the agent for model calls, tool calls, denials and retries, asks the user where the run asks for approval, and shows how the run ended, what it used and what it cost.
- The settings of the application: the provider, the address of its service or of a local server, the model, and the key, entered or named as an environment variable of the service, with a test of the connection. What the test found counts for the settings that it tested, and disappears when one of them changes. The service keeps the settings, so the console client sees the same ones.
- The application finds its service by itself: a service of the user that runs already is used and left running, and otherwise the application starts the service that lies in the directory `service` next to it, and stops it when it closes. The options of the application are the options of that service, and `MTPR_DESKTOP_SERVICE` names another program of the service. Applications that are started at the same moment take turns, so one of them starts the service and the others use it. Before the application stops its own service it names every run that would be lost, also the runs of other clients, and asks: when it closes, and when it connects again because its service does not answer.
- `MTPR.Agent.Presentation`, the view models of the application without a user interface: `ShellViewModel`, `RunViewModel`, `SettingsViewModel` and `ServiceConnector`.
- `AgentServiceProcess` in the client library, which starts the agent service as a process of its own, reads its handshake from its output, and stops it: it asks the service to stop and ends the process when the service does not stop in time.
- The provider choice in the protocol of the service, within version 1: `GET /v1/service/providers` lists the providers, and `PUT /v1/service/provider` chooses the provider that the runs call from then on, with its address and with its key or the environment variable that holds it. The service keeps the provider, the address and the name of the variable in `provider.json` of its data directory, and never a key. A key that a client sends is held in the memory of the service until it stops, and the agent keeps it out of what it sends to the model and out of what it records.
- The check of the connection, `POST /v1/service/check`: the service sends one short request to the model of its settings and says in words what came back.
- The option `--client-process` of the agent service: the service stops when the process of the client that started it ends, also when that process ends without asking the service to stop.
- The counts of a run in its events: `AgentEvent.Counts`, a `RunCounts` with the model calls, the retries, the tool calls and the denied calls up to the event, and `counts` in the `agent` events of the protocol, `CountsInfo` in the client library. They are the numbers that the usage of the run reports at its end, so a client that shows a run does not count its events.
- One service at a time for a data directory: the service holds `service.lock` in it from its start until it stopped. A second service waits for `ServiceOptions.DirectoryTimeout`, 20 seconds, and then does not start and says why.
- `EndpointFile.TakeTurnAsync`, with which a client that starts a service when none runs takes turns with the others, and `FileLock`, a file that one process holds at a time and that the system frees when that process ends.
- `AgentServiceClient.GetProvidersAsync`, `ChangeProviderAsync` and `CheckProviderAsync`, and `ProviderCatalog.NeedsKey`.

### Changed

- A service that is started without `--provider`, `--address` and `--key-variable` calls the provider that a client chose before, and GapGPT when no client chose one. A service that is started with one of the three calls what its options say, as before.
- `ServiceOptions.Provider` and `ServiceOptions.Address` can be left out, and `ServiceOptions.CheckTimeout` limits the check of the connection.
- What the service says about itself names the environment variable that holds the key, `keyVariable`, when a client named one.
- A service that stops removes its endpoint file before it closes its sessions, so no client finds a service that is about to end. A service that cannot write its endpoint file does not start and says why.
- A request of `AgentServiceClient` that still waits when the client is closed, or that is sent afterwards, ends with an `AgentServiceException` that says so. `EndpointFile.Read` does not keep a service from writing or removing the file, and `EndpointFile.Delete` does not fail for a file that it cannot remove.
- The console client says that the endpoint file cannot be read, with the reason, when another program holds it or the user may not read it.
- The workflows run on pushes to the branches of the desktop track, whose names start with `D`, and the coverage leaves the assembly of the views, `MTPR.Agent.Desktop`, out of the measurement.
- `NOTICE` names the third-party components that the desktop application is distributed with.

## M17 — Verified Workflows

### Added

- `verify_change`, which verifies a change in one call: it builds the target with `build_project`, runs every test of the same target with `run_tests` and reviews the changes with `review_code`, and stops at the first step that fails, is refused or leaves no evidence, with the step and the reason. Its success is read from the session and not from the text of a step: a test run without a test, a review that is incomplete or found an error, and evidence that is gone after the review fail it. A verified change is not a completed task; `complete_task` still decides. A run that is cancelled while a step runs ends the call as cancelled, also when that step ended normally. The setting `verifyChange` of the configuration, or `MTPR_AGENT_VERIFYCHANGE`, switches it on; it is off by default, and an agent in the read-only mode is never offered it. The single tools stay, and the instructions of a coding run verify a change with the tool when it is offered.
- Composite tools: `ICompositeTool`, whose call runs other registered tools through the runner of the agent. Every step goes through the executor of every tool call, with its budget, permissions, approvals, removal of secrets and audit log, is reported as an event, and is recorded for the independent reviewer when it is refused. A step has the identifier `<call>.<position>` and names its parent; the audit log writes `parent` for a step and `composite: true` for the composite call, and the limit of the tool calls and the time of the tools count the steps and not the composite call.
- Workflows of the agent, routines that a host chooses by their name and that run without a model: `WorkflowRunner`, `WorkflowRunnerFactory` and the first workflow, `dotnet.verify-module`, which maps the name of a module to its one test project, stops at none or several, and builds and tests that project with the tools of the agent under the sandbox, the permissions, the limits and the audit log of the configuration. Its success means only that the build and the tests passed. A workflow that is stopped ends as cancelled, also when the step that ran at that time ended normally.
- The session host runs a workflow: `SessionTask.Workflow` of the new kind `SessionTaskKind.Workflow`, which `Session.Start` runs without a model and without checkpoints.
- The evaluation counts the rounds of verification of a run and the model calls that they took, where a round counts when its review followed a build that passed and a run of every test that passed, shows the false successes of every scenario and the cost of a run that passed, and runs the workflow of a scenario in place of the agent with `run --workflow`, without a provider, the simulator or a key.
- The scenario `verify-modules`, in which the agent builds and tests two modules in the read-only mode and names the test that fails, with its sample and its workflow.
- The comparisons of both experiments under `evaluation/validation/verify-change-comparison`, with their settings, reports and results.

### Changed

- `ToolCall` carries `ParentId` and the dispatcher of the steps of a composite call, `Steps`.
- `ToolRegistry` refuses a composite tool whose step is not a registered tool or is itself composite, and the dispatcher of a composite call refuses a call that is not one of the steps that the tool declares.
- The agent starts no tool call after its run was cancelled, whatever the call before it returned: neither the next call of the same answer nor the next step of a composite call.
- A setting of the type `boolean` of the configuration can be set by an environment variable.
- `IModelSource.BeginAsync` and `IScenarioSession.RunAsync` of the evaluation take no model for a workflow.
- The usage of a run counts a composite call with its steps, and `result.json` holds `verificationRounds` and `verificationModelCalls`. The report has the column `False successes`, the cost of a run that passed and the section `Verification`.

### Validated with a real model

- Every scenario of M14 ran five times with `verify_change` and five times without it, with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, on one commit. A round of verification took 1.01 model calls of the agent with the tool and 2.56 without it, in every scenario that verifies a change. A run took 21% fewer model calls and 28% fewer prompt tokens, and a task that succeeded cost 0.0178 USD in place of 0.0217 USD, which lies within the spread of the runs. 43 of 45 runs passed with the tool and 44 of 45 without it: the three that did not got an empty answer of the service, and no run ended as a success that was none. The agent verified every change with the tool, 70 calls, and kept the single test run for the tests before a change and for a bug that is reproduced.
- The scenario `verify-modules` ran five times with the agent and five times with its workflow. Both told the module that passes from the module with a test that fails in every run. The workflow called no model and cost nothing, in 2.2 minutes; the agent took 6.6 model calls, 0.0071 USD and 3.8 minutes.
- By this evidence `verify_change` stays a setting that is off by default until a second model confirms it, and workflows get no engine, no definition format and no catalog: a workflow stays a definition in the code that a host chooses by its name.
- The recordings of the rounds of M14 replay with the outcomes of the reference on the agent of M17, 30 of 30 runs, because `verify_change` is off by default.

### Known limitations

- A workflow runs in the session host of a process; the protocol of the agent service does not offer it yet.
- `dotnet.verify-module` finds the test project of a module by its name only.
- A review is not cached, so every verification calls the reviewer where it is required.
- The comparisons measured one model in the text protocol. The effect of `verify_change` on the cost is not established by five runs of a scenario.

## M16 — Native Tool Calling

### Added

- Tool calls in the native form of every provider that offers one. The setting `toolCalls` of the configuration, or `MTPR_AGENT_TOOLCALLS`, chooses `text`, the protocol of the agent in the text of a reply; `native`, in which the tools go with every request in the form of the provider and every result goes back as a message of its own, bound to its call; or `auto`, which starts natively and goes on with the text protocol for a run whose service refuses the tools of its first request with `400` or `422`, which the event `NativeToolsRefused` reports.
- The chat completions protocol of OpenAI, GapGPT and the OpenAI-compatible servers sends `tools` and reads `tool_calls`, also from a stream; the Messages protocol of Anthropic sends `tools` with their input schemas and reads `tool_use` blocks, with the results as `tool_result` blocks; the generate-content protocol of Google sends function declarations and reads `functionCall` parts with their thought signatures, with the results as `functionResponse` parts.
- The instructions of the native form say that the tools come with the conversation, and list none. A call without a name or with arguments that are no JSON object is answered as a call that cannot be read and bound to its identifier; a call that a reply of the native form writes as text does not run.
- The entry `model.called` of the audit log records the purpose of a call, `agent` or `review`, and the cached and the reasoning tokens that the service reports. `TokenUsage` carries them, and a value that a service does not report is unknown.
- The provider simulator reads the tools, the calls and the results of the native form of every protocol, delivers the calls of an answer in that form, complete and streamed, and shows a responder the tools that a request offers. A recording keeps the form of its run, and replays in it.
- The evaluation runs a scenario in the form of its settings, writes the form and the cached and reasoning tokens, the calls and tokens of the reviewer and the fallbacks to the text protocol into `result.json`, and shows the form of every run and a table of the tokens in the report.
- Every sample scenario passes in the native form, and a recording of a native run replays in it.
- The comparison of the two forms under `evaluation/validation/native-comparison`, with its settings, its reports and its results.

### Changed

- `ISystemPromptBuilder.Build` takes the form of the tool calls.
- `ChatMessage` carries the native calls of a message of the model and, in the new role `ChatRole.Tool`, the result of a call with its identifier. `ConversationCompactor` counts the arguments of the calls, and replaces the long arguments of an earlier call with a note that is still a JSON object.
- `IModelSource.BeginAsync` of the evaluation returns the form of the answers with the model.
- The report of the evaluation has the column `Form` and a table of the tokens.
- CI runs the tests of the core and of the evaluation after every other test project. With the samples of the native form they kept a Windows runner so busy that xUnit gave up on the test process of another project, which did not answer within 60 seconds.

### Fixed

- What a command writes and Git ignores, such as the output of a build that a model starts with `run_command`, is no change of the task. Before, it was recorded as one, and every later review and coverage of the task failed with `Changed path ... is ignored by Git and cannot be reviewed`, until the run reached its iteration limit. A file that Git tracks is a change whatever the rules of Git say about its name.

### Validated with a real model

- Every scenario of M14 ran twice in each form with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, and twice in the native form with the deployment that GapGPT hosts in Iran. The text protocol passed 18 of 18 runs, the native form 17 of 18 and the deployment hosted in Iran 17 of 18; neither run that did not pass failed because of its form. The text protocol could not read 17 tool calls in 9 runs, the native form one. The native form needed 19% more model calls and 12% more cost for a run that passed, because the model makes fewer calls in one answer in it, so the text protocol stays the default. The deployment hosted in Iran, which answered the text protocol with nothing in M15, works in the native form and was the cheapest of the three.
- The recordings of the rounds of M14 replay with the outcomes of the reference on the agent of M16, in the text protocol in which they were made.

### Known limitations

- A server that ignores the tools of a request without refusing them leaves the model in the native form without a way to call a tool; it needs `text`.
- Only a refusal of the first request with `400` or `422` counts as a refusal of the tools.
- The native form was measured with the API of GapGPT only. The protocols of Anthropic and Google are covered by tests and by the simulator, not by their services.

## M15 — Agent Service

### Added

- A session host under `src/MTPR.Agent.Hosting`: a layer without a UI and without a network that opens sessions on workspaces with the settings of M12. A session runs one task at a time, numbers what happens in its runs as events and keeps them while it is open, and leaves the requests for approval to its clients. A workspace has one session at a time, and a session that is being closed keeps its workspace until its run has ended. It is the one place that assembles the agent.
- The agent service under `src/MTPR.Agent.Service`: the session host behind version 1 of a documented protocol, HTTP with JSON for the commands and Server-Sent Events for the events of a session. It listens on `127.0.0.1` and a port that it chooses at its start, and every request needs the secret that it creates at its start. A request from another address, under another host name or from the page of another site is refused. The handshake with the version, the address and the secret is the first line of its output and lies in an endpoint file that only the user can read.
- Requests for approval over the protocol: a request is an event, any client that holds the secret may answer, the first answer decides, and a request that nobody answers counts as denied after ten minutes, a setting of the service. The audit log records which client started a run and which one answered a request, and that a request expired.
- Reconnection: a session lives in the service, not in a client. A client that connects again names the last event that it has and gets every event after it, so a client that was closed finds its run again. The events of a session end after the end of its run when the session is closed or the service stops.
- Settings and keys of the service: the configuration of M12 belongs to the service, clients change it through the protocol, and the changes are one more configuration file in the data directory, checked by the same loader. The key of the provider lies in an environment variable of the service; the protocol says whether it is set and never shows it.
- A client library under `src/MTPR.Agent.Client`, which refers to nothing of the agent: the messages of the protocol, the handshake, the endpoint file, and `AgentServiceClient`, which sends the commands and follows the events, connecting again by itself.
- A console client under `src/MTPR.Agent.Cli`: `run` starts a task and shows the run live, answers the requests for approval as the user says, a line only the request that it was asked for, and stops the run on Ctrl+C; `attach` follows a run again from its start; `sessions`, `close`, `settings`, `status` and `stop` manage the service.
- The evaluation runner runs a scenario through the agent service with `--through-service`: it starts a service for the run and drives its session through the protocol. A recorded run of M14 replays through the service with the outcome that it has without it. The workflow `Replay` and `replay-reference.ps1` replay the rounds through the service on request.
- The protocol reference, and guides for whoever writes a client and whoever runs the service.
- `--settings <file>` of the command `run` of the evaluation adds a configuration file to every run, after the settings of its scenario: the prices of the models and the limits of a run against a service, which the baseline with an API uses.
- The baseline with an API under `evaluation/validation/api-baseline`: every scenario of M14 twice with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, with its report, its results and its settings. All 18 runs passed. The deployment that GapGPT hosts in Iran answers the text protocol with nothing, and is measured with the native form of M16.

### Changed

- The evaluation runner opens a session of the session host for every run instead of assembling the agent by itself. The provider catalog moved to the session host.
- The settings of a continuation lie in `continuation.json` of the settings of a run, which is listed from the start and written before the task is continued.

## M14 — Live Model Validation

### Added

- An evaluation runner under `tools/MTPR.Agent.Evaluation`: a program that runs a scenario with one command. It is the first host of the agent in the repository: it reads the configuration of M12, starts the agent with its sandbox, its permissions, its limits and its audit log, lets the agent work on the task of the scenario, and checks what the agent left behind. The agent does not refer to the runner, and the runner is not shipped with it.
- Three sources for the answers of the model: a responder who answers through the provider simulator of M13, which needs no key; a recording that the simulator replays; and, with `--live`, the service of a provider, with a key from an environment variable that the agent keeps to itself.
- A scenario set under `evaluation/scenarios`: nine small repositories, each with a task, settings and checks. They cover an answer without a change, a feature with its tests, a bug fix, a refactoring, test generation, a change in several files, a task that needs the knowledge tools, a call that the permissions deny, and a task that is continued after a limit. A scenario is data: a new one needs no code.
- Checks that do not ask the model: the tests of the repository together with tests that the agent never saw, tests that have to fail on a version of the code with a defect, the content of a file, files that must be unchanged, facts in the final answer, and calls that the permissions denied. Every run is also checked for its completion and for an audit log that verifies.
- Runs that tell a model nothing but the task: a run that a responder or a service answers is numbered, its workspace starts with a commit like that of any repository, and its task has an identifier that says nothing. The result and the output of the command say which scenario a number stands for. The run of a recording keeps the name of its scenario.
- A sample for every scenario under `evaluation/samples`: a script of answers that solves it. The samples run with the tests, so a scenario that cannot be solved and a check that refuses a solution are found when they are written.
- A result file for every run and a quality report in Markdown for all runs of one or several directories: whether the checks passed, the status, the iterations, the model calls, the retries, the tool calls that could not be read or were refused, the answers that the agent did not accept as final, the tokens, the cost and the duration, and the calls of every tool. A rate is given only for a scenario that ran several times, and estimates are marked.
- The commands `list`, `run`, `report` and `probe`. `probe` sends what a provider of the agent sends to its real service and shows what comes back; without a key the request costs nothing.
- The commands `next` and `show` of the provider simulator write what they show to a file with `--output`, for a responder whose terminal or tool shows less than the instructions of the agent.
- Regression recordings under `evaluation/regressions`: every defect that the validation showed is kept as the recording that shows it, and a test replays it.
- A guide for whoever runs the scenarios, validates the agent with a responder, reads the report or compares a provider with its service.
- A workflow `Replay` that is started by hand. It replays the recordings of the validation rounds on the agent of a branch, compares every run with `evaluation/validation/replay-reference.json`, and uploads the reports of the runs. `.github/scripts/replay-reference.ps1` does the same on a developer machine.

### Changed

- A conversation reaches the model with line feeds on every system. Before, the agent built its messages with the line ends of the system that it ran on, so a model on Windows read instructions with two kinds of line ends, and a file of Windows reached the model with carriage returns everywhere. A file keeps its own line ends.
- A failed model call says what the service said. `LanguageModelException` carries the message of the error that the service returned, on one line and within a limit, behind the status. Before, the status was all that a user saw. The providers of the three protocols report a failure this way, for a complete call and for a stream.
- The Google provider waits as long as a busy service asks in the details of its error. Before, it read a header only, which the service does not send.
- An agent in the read-only mode is told how its run ends. Its instructions describe a run that inspects and answers, and say that a call that changes a file or starts a program is refused unless a rule of the host allows it. Before, they were the coding workflow, which sent a model into a build, a test run and a review that the permissions refuse. An engineering task keeps the coding workflow.
- The coding workflow names the target of the build and of the tests: the same for both, and a project after a change of source code. Before, a model that built a solution learned from the completion check that it had to build, test and review a second time.
- The independent reviewer is told which calls the host refused, by its permissions, by a policy or by a denial of the user, and reports a requirement that only such a call could have met as a warning. `CodingSession.RefusedCalls` keeps these calls for the run. Before, the reviewer reported what the permissions forbid as an unmet requirement, which blocks completion and which the agent cannot resolve.
- The request to the independent reviewer keeps the characters of a change as they are written. Before, every plus sign, angle bracket, apostrophe, quotation mark and backtick was a code of six characters.
- The independent reviewer reads a review that comes in a code fence or with a sentence around it. Before, such an answer left the review incomplete. An answer without an object that can be read is reported as no JSON.
- `CodingSystemPromptBuilder` accepts whether the permissions are read-only.
- The output of a command is read as UTF-8 on every system, and `ProcessCommandRunner` tells the command line of .NET to write UTF-8. Before, the agent read the output with the code page of the console of its host, so on Windows a letter outside of ASCII in the output of Git, of a build or of a test run reached the model as other characters.
- `search_files` leaves out what tools write: the data of Git and of editors, build output and installed packages, by the directory names that the analysis of the repository uses. Such a directory is not entered, and it is searched when it is named as the path of the search. Before, the build output of a repository filled the hits of a search.
- `search_files` reads the files whose names start with a dot on every system. Before, it skipped them on Linux and macOS, where such a name counts as hidden.
- The independent reviewer is given what the author looked up in the documentation: every search of `search_documentation` with what it returned. `CodingSession.Lookups` keeps the searches of a run, and `LookupTrackingTool` records them. Before, a reviewer could not tell whether a task that names documentation outside of the repository was done by its rules, and a careful one called its input insufficient, which blocks completion and which no change resolves.
- An incomplete review says why. When the reviewer marks its review as incomplete, the report holds what the reviewer found missing. Before, the author read only that the review was not complete.
- A run ends when the model gives its final answer again and again while the task is not complete. An answer that is not accepted counts as an iteration without a successful tool call, and `maxConsecutiveFailures` such iterations in a row end the run as failed, with what is missing. Before, the loop refused every such answer in the same words up to the iteration limit. The refusal now ends with a sentence on how the work goes on.
- A tool call in the form of another tool protocol is not taken for a final answer. A reply that names a tool of the agent in markup or in JSON, or that holds a block named almost like `tool_call`, is answered as a tool call that cannot be read, with the form of a tool call. Before, such a reply was refused for what the task lacked, or accepted as the answer of a run that lacked nothing.
- A call of a tool that does not exist is answered with the names of the tools that exist. The permissions decide nothing about such a call and the user is not asked to approve it. Before, the answer was the unknown name alone, and in the read-only mode a refusal by the permissions.
- `read_file`, `list_directory`, `search_files` and `analyze_repository` say what is wrong with a path in the words of the workspace: a directory where a file is expected, a file where a directory is expected, and a path that does not exist, each with the path as the model wrote it. Before, the model read the message of the system with the full path of the workspace, and for a directory on Windows that the access is denied.
- `search_files` takes a file as its path and searches that file. A hit names its file by its path in the workspace, wherever the search started. Before, a hit was named relative to the directory of the search.
- One CI workflow builds the solution and runs every test once on Ubuntu, Windows and macOS, and enforces 100% line and branch coverage on each. Before, the coverage workflow built and tested the solution on Ubuntu a second time, and only Ubuntu enforced the coverage. Every job shows its coverage as a notice and uploads its test results and its coverage report. The workflows use the actions that run on Node 24.

### Validated with a real model

- Every scenario ran once with a real model that answered as a blind responder, and all nine runs passed their checks. The report, the results and the recordings of the round lie in `evaluation/validation/blind-1`. The requests of that round named the scenario to the responder, which the runner no longer does; the operations guide says what the round is evidence of.
- Every scenario ran a second time, with six models in the chats of a chat application and in runs that named no scenario. Eight of the nine runs passed their checks. The round lies in `evaluation/validation/blind-2`, with the relay that handed the requests to the chats. What it showed is fixed, each defect with a regression test that replays a recording.
- Every scenario ran a third time, on the agent after the fixes, in a round that was planned before it ran: three runs of the second round with the same models in the chat application, and all nine scenarios with the assistant of the first round. All twelve runs passed. The reviewer completed its review of the scenario that needs the documentation twice, also for the model whose run it blocked in the second round. The mistakes that the other fixes answer did not occur. The round lies in `evaluation/validation/blind-3`.
- The recordings of the three rounds are the reference for later milestones: they answer the agent again without a model. On the agent after all fixes the replay of the first round passes nine of nine runs, the replay of the third twelve of twelve, and the replay of the second seven of nine. Its other two runs end as failed at the third final answer in a row that the agent does not accept; one of them had passed in the round, after nine such answers. `evaluation/validation` holds the reports and says how a round is replayed.

### Verified against a real service

- The address of the first provider, GapGPT, is the address of its service, and the service refuses a request without a key with the status and in the error format that the provider and the simulator expect. The comparison is dated in the operations guide.

### Known limitations

- An answer that comes through a responder is not the answer of the service of a provider: the instructions reach the responder as a text, an assistant that answers has instructions of its own, and nothing is known about the real tokens and their price.
- The limits and the failures of a real service are simulated in a run with the simulator, not met.
- The runs of a validation are few. They show defects and what the agent can do, and they give no rate.
- The scenarios are small C# repositories. Large repositories, other languages and public benchmarks are not part of the set.
- A rule of the permissions that protects a path holds for the file tools. A command that the permissions allow or that the user approves can still change the file, which a run with a real model did with `git apply`. The check for unchanged files shows such a run.
- The calls that a run was refused are not kept in a checkpoint. A task that is continued tells its reviewer of the calls that its current run was refused.
- The independent reviewer is given what a search of the documentation returned, and not what the agent read in any other way. The searches of a run are not kept in a checkpoint.
- A final answer that quotes a tool call of the agent in JSON or in markup is answered as a tool call that cannot be read.
- A model that goes on after several final answers that were not accepted is cut short: the run ends at the third in a row, which is the setting `maxConsecutiveFailures`. One run of the second blind round passed after nine.
- A model that is reached through a chat application answers with the instructions and the tools of that application around it.
- Three fixes after the second blind round have no blind evidence: for a reply in the form of another tool protocol, for a final answer that is refused again and again, and for a call of a tool that does not exist or of a path of the wrong kind. The mistakes that they answer did not occur in the third round, so they rest on their regression recordings and on the replays.
- The coverage reports the field of a `const decimal` as a line that never ran, and the tool for untested code names it.
- The usage that a service reports, the wait that it asks for, its time limit and its streams need a key and were not compared with a real service yet.

### Documentation

- [Implementation details](../coding/m14_live_model_validation.md)
- [Build guide](../building/m14_live_model_validation.md)
- [Testing](../testing/m14_live_model_validation.md)
- [Operations](../operations/m14_live_model_validation.md)

## M13 — Provider Simulator

### Added

- A provider simulator under `tools/MTPR.Agent.ProviderSimulator`: a program that answers the calls of the providers of the agent on the local machine. A host gives a provider the address of the simulator instead of the address of its service, and the agent is tested through the calls that it really sends, without a key and without a payment. The agent does not refer to the simulator, and the simulator is not shipped with it.
- Six providers on one port, each under a path of its own: `openai`, `gapgpt`, `openai-compatible` and `local` speak the chat completions protocol, `anthropic` the Messages protocol and `google` the generate-content protocol. A request is checked as the service checks it: its path, the way its key is sent and the form of its body. A local server needs no key.
- Complete and streamed answers in the format of each protocol, with an estimate of the tokens as the usage, the reason of the end, and an answer that is cut off at the token limit of its request.
- An exchange store: a SQLite database that keeps every request as what it adds to its conversation, with its answer. A key is never stored.
- A responder interface: a call waits until a responder answers it. `SimulatorClient` and the commands `waiting`, `next`, `show` and `answer` read the waiting requests, in full and as what is new, and answer them; the same interface is available over HTTP under `/simulator/`.
- Runs and recordings: every run is recorded. The commands `runs`, `run`, `export` and `import` list the runs, start one, write a run as a text file and store a recording. A `Recording` is JSON with one line of a conversation per line.
- Replay: a simulator that is started with a recording, and a run that names a stored run, answer from it in its order. A request that is not the recorded one is noted, and refused when the replay is strict. A script is a recording that holds only answers.
- Simulated failures: a status, a wait that the provider asks for, a late answer, an answer that cannot be read, a connection and a stream that break off, and the refusal of a request that is too long, by itself for a request beyond the context that is set for the simulated model.
- `SimulatorHost` starts a simulator inside a test on a free port, and `ProviderProfile` names a provider and its base address.
- The package `Microsoft.Data.Sqlite`, for the simulator only.
- A guide for whoever runs the simulator, answers as a responder or keeps recordings.

### Known limitations

- The simulator and the providers of the agent were written from the same reading of the public API references. What was compared with a real service since, and what was not, is listed in the operations guides of M13 and M14.
- A message is a text. Calls of tools of a service, images and other kinds of content are rejected.
- Any key and any model name are accepted, a field that a protocol does not know is ignored, and the rules of a service about a conversation are not simulated.
- The usage is an estimate of four characters for a token.
- One run is the current one, and one responder answers at a time.
- A replay expects the requests of its recording in their order.
- The simulator has no login. It listens on the local machine only and refuses a request that is not one of a local program.

### Documentation

- [Implementation details](../coding/m13_provider_simulator.md)
- [Build guide](../building/m13_provider_simulator.md)
- [Testing](../testing/m13_provider_simulator.md)
- [Operations](../operations/m13_provider_simulator.md)

## M12 — Production Readiness

### Added

- Production options: `ProductionOptions` is an optional argument of `AgentRunnerFactory.CreateForCoding` and `AgentRunnerFactory.CreateForEngineering`. With it every model call, tool call, command and approval of a runner passes the permissions, the limits, the retries, the secrets, the audit log and the measurements. Without it the agent behaves as before, except for the changes below.
- Permissions: `PermissionOptions` with four modes (`Default`, `AcceptEdits`, `ReadOnly`, `Autonomous`) and rules that allow, ask or deny by tool, by kind of access (read, write, execute, state, extension) and by a pattern for the path, the command line or the Git operation of a call. The most restrictive rule that describes a call decides. A refused call is reported to the model with the rule or the mode that decided.
- Sandbox for commands: `ProcessCommandRunner` accepts `SandboxOptions`. A command then is one of the listed programs, starts in the workspace, inherits only the listed environment variables, and keeps a bounded part of its output. A `SandboxLauncher` starts every command through a program of the host that isolates it.
- Resource limits: `ResourceLimitOptions` limits the duration, the model calls, the tokens, the cost and the tool calls of a runner, and the size of a tool result. A run that used up a limit ends with the new status `ResourceLimitReached`, and an engineering task is continued afterwards by a new runner.
- Usage and cost: the outcome of a run carries a `RunReport` with the model calls, the retries, the tokens, the cost, the tool calls, the commands and the durations, per model and per tool. `PricingOptions` holds the prices of the models; tokens are estimated when a provider reports none.
- Measurements: `AgentTelemetry` publishes counters and durations of runs, model calls, tokens, cost, retries, tool calls, commands and permission decisions through the metrics of .NET under the meter `MTPR.Agent`.
- Error recovery: with `RetryOptions` a model call that failed for a passing reason is tried again with a wait that doubles. `LanguageModelException.RetryAfter` carries the wait that a provider asks for, and the providers of the shared OpenAI protocol, the Anthropic provider and the Google provider read it from the response.
- Audit log: `FileAuditLog` writes every event, model call, tool call, approval, command and run to a file with one entry per line. Every entry carries the hash of the entry before it, optionally calculated with a key of the host, and `AuditLogVerifier` finds the first entry that was changed, removed or inserted. `IAuditLog` lets a host keep the entries somewhere else.
- Secrets: `SecretRedactor` removes the values that the host names, or the values of the environment variables whose names look like the names of secrets, from tool results, from the execution log and from the audit log.
- Configuration: `AgentConfigurationLoader` reads the settings from JSON files in the order of the host and from environment variables with the prefix `MTPR_AGENT_`, checks them as a whole and reports every problem at once in a `ConfigurationException`. `AgentConfiguration` creates the options of the agent, of the sandbox and of production from them.
- Execution log events: permission denied, model retried, limit reached and usage reported.
- Guides for the people who deploy, operate and monitor the agent.
- An end-to-end suite with the category `EndToEnd`: four new tests run the agent the way a host runs it, with the configuration read from files, the commands in the sandbox and the audit log in a file, on a real project.

### Changed

- A file tool reaches no file outside the workspace through a link. `WorkspacePathPolicy` resolves the links of a path and rejects a path whose real place lies outside the workspace. Before, a link inside the workspace could name a file anywhere.
- `search_files` and the walk over the files of the repository, which the analysis, the knowledge and the package tools use, do not follow links. Before, they read the files behind a link to a directory, and `update_package` could change a project file there.
- `ProcessCommandRunner` closes the input of every command and tells Git not to ask for a user name or a password. Before, a command that asked for input waited until its time limit.
- `AgentRunner` ends a run as failed when the model call fails in a way that the provider did not announce, such as a broken connection or an answer that does not arrive in time, and when an unexpected error happens inside the loop. Before, such a failure left the run as an exception, and the outcome of an engineering task was not saved.
- `AgentRunner` accepts a monitor, and `AgentResult` has a `Report` that is `null` without one.
- A tool passes on that a limit of the run is used up instead of reporting a failed call.
- The end-to-end tests of the earlier milestones carry the category `EndToEnd`.

### Known limitations

- A command is not isolated by the operating system unless the host configures a launcher. The launchers in the documentation are examples that are not tested.
- The memory and the processor time of a command are not limited, and the limits of a run are checked between steps.
- The rules for reading do not cover the indexes of the knowledge, the output of Git and the output of commands.
- An approval request of an extension that the host started itself reaches the user directly.
- Secrets are removed by their exact value. A secret in another form, and a secret that the host does not know, are not recognized.
- An audit log without a key can be rewritten by whoever can rewrite the whole file, and a log that was cut off at its end is noticed only by a host that kept the hash of its last entry.
- Tokens are estimated when a provider reports none. The cost is calculated from the prices of the host and is not an invoice.
- There are no traces, a stream is not retried, and there is no second model to fall back to.
- An engineering task cannot complete in the read-only mode.
- Behavior with a real model provider is not validated.

### Documentation

- [Implementation details](../coding/m12_production_readiness.md)
- [Build guide](../building/m12_production_readiness.md)
- [Testing](../testing/m12_production_readiness.md)
- [Deployment](../deployment/m12_production_readiness.md)
- [Operations](../operations/m12_production_readiness.md)
- [Monitoring](../monitoring/m12_production_readiness.md)

## M11 — Autonomous Software Engineering

### Added

- Engineering tasks: a task with a kind (feature, refactoring, bug fix, regression fix, test generation, migration, dependency upgrade or general), an optional target and an identifier. `AgentRunnerFactory.CreateForEngineering` creates the runner of one task from `EngineeringOptions`; `EngineeringTaskRunner` starts a task and continues one.
- Workflows: the kind of a task adds its workflow to the instructions of the run, behind the coding workflow.
- Evidence for completion, on top of the build, the tests and the review of a coding task: a feature and a migration finish their plan; a refactoring, a migration, a dependency upgrade and test generation start from a baseline of passing tests and are compared with it; a bug fix and a regression fix need a test that failed during the task and passes at the end, and a recorded cause; a dependency upgrade needs a recorded version change.
- Baseline: the tests of the target run before the first iteration of a task that needs one. A task whose tests do not pass is not started.
- Test runs as evidence: every test run of a task is kept with its target, its filter, its outcome and the names of its failed tests, which are read from the result files of the test runner.
- `edit_file` replaces exact parts of a file, all edits of a call or none; `move_file` and `delete_file` move and delete files. All three need approval and are tracked as changes.
- `run_tests` accepts a test filter. A filtered run is evidence and verifies nothing.
- `git` shows a commit, names the commit of every line of a file, accepts a revision for the diff and the log, and creates a branch.
- `find_references`, a knowledge tool, lists where a name is declared and used, with the role of every place and the member that contains it.
- `find_untested_code` lists the lines that the last run of every test did not execute and the conditions that were only partly taken.
- `list_packages` lists the packages with their versions and the files that define them; `update_package` changes a version where it is written, keeps the form of the file and records the upgrade.
- `record_progress` keeps the progress notes of a task: what was done, what was found out and what remains.
- `prepare_pull_request` composes the title and the description of a pull request from the evidence of the task and from Git. A host can require it for completion. Nothing is pushed.
- Task checkpoints: the state of a task is saved in a file outside the workspace when the task starts, after every iteration and at the end of a run. `ResumeAsync` continues a task in a new runner with its plan, its notes and its evidence; `FileTaskCheckpointStore` lists and reads the checkpoints.
- Long-running tasks: `AgentOptions` accepts a limit on the characters of the conversation. Older long messages are shortened when it is exceeded.
- Execution log events for engineering tasks: task started, task resumed, baseline completed, checkpoint saved, checkpoint failed and conversation compacted.
- Tests at four levels, including two end-to-end tests that run the engineering agent as assembled in production on a real project: a bug fix that is continued after the iteration limit and prepared for a pull request, and a refactoring that cannot lose a test.

### Changed

- `AgentRunner` accepts a checkpointer and calls it after every iteration and at the end of a run. A checkpoint that cannot be saved is logged and does not change the outcome.
- `AgentToolRegistryFactory.Create` registers the three file tools, and `AgentToolRegistryFactory.CreateForCoding` registers the engineering tools after the coding tools, so a coding task has them as well.
- The coding workflow names the tools that change, move and delete files.
- The completion rule that the target covers every changed path accepts a source file that was deleted or moved, a file of a referenced project that the target compiles, and `Directory.Build.props`, `Directory.Build.targets` and `Directory.Packages.props` above a project of the target. Before, a task could not be completed after it deleted a source file.
- A test run records its names and its evidence; the verification results of a coding task are unchanged.
- The physical location of a workspace is resolved through every link, also through the links in the target of a link. The coverage evidence of the review uses it, so a workspace behind such a link is no longer reported without coverage.
- Reading a text file in its own form, with its byte order mark, is shared between the edit tool and the package tool, and the rule for a path below a location is shared between the tools that accept a path.
- `ProcessCommandRunner` starts every command with profiling switched off. Before, a profiler that was attached to the agent, for example by a coverage tool, was inherited by every build, compiler and test process of a command and made them several times slower.
- The tests that run the real SDK share one time limit of fifteen minutes that only stops a test that hangs. Before, limits of two to six minutes failed these tests on a slow or busy machine.

### Known limitations

- The host names the kind of a task. It is not derived from the description.
- A reproduction is a test that failed during the task, and a lost test is noticed by the number of tests, not by their names.
- A baseline needs a target whose tests pass. Tests that fail at random can stop a task or block its completion.
- References are found by name without resolving it, in C# only.
- Untested code is known only after a passing run of every test.
- The package tools do not know which versions exist, and until D2 they did not follow a version that is the value of a property.
- A checkpoint does not contain the files of the workspace, nothing is rolled back, and one process works on a task at a time.
- The conversation is limited by characters, and old messages are shortened, not summarized.
- A pull request is described, not opened.
- Behavior with a real model provider is not validated.

### Documentation

- [Implementation details](../coding/m11_autonomous_software_engineering.md)
- [Build guide](../building/m11_autonomous_software_engineering.md)
- [Testing](../testing/m11_autonomous_software_engineering.md)

## M10 — Advanced Context

M9, the MTPR extension, is deferred until the MTPR project is complete, so M10 follows M8. M10 does not depend on M9.

### Added

- Workspace knowledge: what the agent can find out about a workspace without reading whole files, and what it remembers about it. The host creates it with `WorkspaceKnowledgeFactory` and `KnowledgeOptions` and passes it to the agent. It adds tools, context for the instructions of every run, and a journal of the runs.
- Symbol index: the types and members of the C# files with their signature and documentation summary, read from the syntax without compilation. `find_symbols` finds declarations by name, kind and path, and lists the outline of a file.
- Code search: `search_code` finds the declarations that match a description, ranked by relevance over names, signatures and documentation comments. Identifiers are split into their words, and every word is reduced to its stem, so that `parse` finds `Parser` and `parsing`.
- Documentation index: the sections of the Markdown files of the workspace and of knowledge directories outside it. `search_documentation` returns the sections that match a question with their place.
- Dependency graph: `get_dependency_graph` returns the project references with the build order, the layers, the transitive dependencies and dependents, missing references and a dependency cycle.
- Architecture knowledge: `describe_architecture` describes the projects in dependency order and the namespaces with their size and their imports. A short form is part of the instructions of every run.
- Memory: `remember` stores a note, `recall` searches the notes and the outcomes of earlier runs, and the agent runner records the outcome of every run. The memory is one file outside the workspace, and a run starts with the entries that match its task and with the latest ones.
- Optional retrieval: when the host enables it, the documentation sections that match the task are added to the instructions of the run.
- Indexes that follow the workspace: every query reads the files again and processes only those whose content changed. Nothing is stored and nothing runs in the background.
- Execution log events for the knowledge: context provided, warning, failed and memory stored.
- Tests at four levels, including labelled questions that measure the search quality on a fixed workspace, and an end-to-end test that runs the coding agent as assembled in production on a real project and starts a second agent from the memory of the first.

### Changed

- `AgentRunnerFactory.CreateForCoding`, `AgentToolRegistryFactory.Create` and `AgentToolRegistryFactory.CreateForCoding` accept the knowledge of the workspace. Its tools follow the built-in tools and precede the tools of extensions, and its context precedes the context of extensions.
- `AgentRunner` accepts a run journal and passes the outcome of every run to it after the run was logged as completed. A journal that fails is logged and does not change the outcome.
- The limits and the shortening of context text are shared between the context of extensions and the context of the knowledge. The context of extensions is unchanged.
- The rule that recognizes test code by its directory is shared between the coverage evidence of the review and the knowledge.

### Known limitations

- The search compares words and their stems. It does not find another word for the same thing, the stem rules follow English, and no embeddings are used.
- Symbols are indexed for C# and documentation for Markdown. The symbol index does not resolve names, so it cannot answer who calls a method.
- Project files are read as they are written, without evaluating conditions, imports and properties, and only one dependency cycle is reported.
- Every query reads the indexed files again. Files beyond the limits on number and size are not indexed.
- The indexes and the memory are not safe for concurrent use, the memory is a plain text file, and there is no tool that removes a note.
- The conversation inside a run is not shortened or summarized.
- Behavior with a real model provider is not validated.

### Documentation

- [Implementation details](../coding/m10_advanced_context.md)
- [Build guide](../building/m10_advanced_context.md)
- [Testing](../testing/m10_advanced_context.md)

## M8 — Extension System

### Added

- Extension system: an extension is a folder with an `extension.json` manifest and assemblies. It is built outside the solution, installed by copying, and adds tools and context to the agent without a change to the core.
- Extension API: `IAgentExtension` with a start step that returns `ExtensionContributions` and a stop step, `IContextProvider` for context sections, `IWorkspaceChangingTool` for tools that change workspace files, and `ExtensionContext` with the manifest, the folder, the settings and the services of the built-in tools.
- Discovery by manifest: identifier, name, semantic version, API version, entry assembly, entry type and an optional schema of the settings. Unknown and repeated properties, identifiers that are used twice and other API versions are rejected.
- Extension manager (`ExtensionManager`, composed by `ExtensionManagerFactory`): starts every enabled and valid extension, reports the state of each one (active, disabled, failed or deactivated), and stops them in reverse order.
- Configuration per extension: an enabled flag and settings, read by `ExtensionConfigurationParser` and validated against the schema of the manifest before code is loaded.
- Isolation: a load context per extension with its own libraries, the API assembly shared from the host, assemblies loaded from memory so that files are never locked, a time limit on every call into an extension, and failures that are recorded for one extension only. Extensions are never loaded from the workspace.
- Extension tools in the namespace of their extension (`<extension id>__<tool name>`), validated and frozen at the start, and registered after the built-in tools.
- Extension context: sections that are collected for every run, attributed to their extension, limited in size and appended to the instructions.
- Execution log events for extensions: activated, deactivated, disabled, failed, warning and context provided.
- Tests at three levels, including extensions that are compiled and installed during the test, and an end-to-end test that builds an extension with the real SDK outside the solution and runs the coding agent as assembled in production.

### Changed

- `AgentRunnerFactory.CreateForCoding`, `AgentToolRegistryFactory.Create` and `AgentToolRegistryFactory.CreateForCoding` accept the active extensions. In a coding task, an extension tool that changes the workspace discards the build, test and review results.
- `AgentRunner` accepts a context builder and appends its context to the instructions of every run. The start of a run is logged before the instructions are built.
- `ToolExecutor` reports a tool whose arguments schema cannot be evaluated as a failed call instead of throwing.
- `ChangeTrackingTool` can ignore the `path` argument of a call and find the changes in the workspace content.

### Known limitations

- Extensions run in the process of the agent with its permissions. Isolation protects against faults, not against hostile code.
- A call that exceeds its time limit is abandoned, not stopped.
- Dependencies are found next to the entry assembly only. Native libraries, satellite resources and assets for a runtime identifier outside that folder are not loaded.
- Extensions are started once per manager. There is no reload of a single extension and no dependency between extensions.
- There is no separate package for the extension API.
- Behavior with a real model provider is not validated.

### Documentation

- [Implementation details](../coding/m8_extension_system.md)
- [Build guide](../building/m8_extension_system.md)
- [Testing](../testing/m8_extension_system.md)

## M7 — Code Review

### Added

- Review phase before completion: the `review_code` tool reviews the changes of a task and reports findings, a summary by severity and the reasons for an incomplete review.
- Change input read from Git: commits since the task baseline, staged changes, unstaged changes and untracked files, captured twice to detect concurrent changes.
- Deterministic checks for change size, code quality, test coverage, architecture, regression risk and test effectiveness.
- Coverage evidence bound to the test run: `run_tests` collects coverage into a directory of its own, and the review requires that the run executed every changed production file.
- Changed C# files without executable code need no coverage entry; this is decided from their syntax.
- Independent substantive review by a separate model invocation that receives only the task requirements, the changes and the verification evidence.
- Secondary analysis that attaches the supporting evidence and a confidence level to each finding.
- Coverage workflow in CI that fails below 100% line or branch coverage and uploads the test results and the coverage report.
- End-to-end tests with a real Git repository, build, test runner and coverage collector, including the whole agent loop assembled as in production.

### Changed

- `complete_task` and the final answer also require a complete review without errors of the current workspace state. A change or a test run discards an earlier review.
- The coding workflow instructions include the review as a step between the tests and completion.
- The cross-platform CI workflow also runs for `temp/**` branches.

### Known limitations

- The independent reviewer may be the same model as the author, and behavior with a real model provider is not validated.
- The deterministic checks rely on naming conventions and on the changes that the agent tools recorded.
- Coverage is checked per changed file, not per changed line.
- Binary changes cannot be reviewed, and a file in another language than C# always needs a coverage entry.
- Projects must support the cross-platform coverage collector.

### Documentation

- [Implementation details](../coding/m7_code_review.md)
- [Build guide](../building/m7_code_review.md)
- [Testing](../testing/m7_code_review.md)

## M6 — Git Integration

### Added

- Read-only git operations: `branch` (shows current branch) and `summary` (shows staged, unstaged, and untracked files via `git status --short`).
- `GitTool.ReadOnlyOperations`: centralized list of read-only operations used by `ChangeTrackingTool` to preserve build and test verification state.
- `CommitMessageValidator`: validates commit messages against `type(scope): summary` format before approval and execution.
- `commit --all` flag: when true, runs `git commit -a -m <message>` to stage all tracked changes; never stages untracked files.
- Dynamic approval messages for commit operations: shows file count and whether staged-only or staged+unstaged tracked files will be committed.
- `CommitMessageGenerator`: analyzes `git diff --stat` output to generate conventional commit messages with type, scope, and summary inference.
- Scope sanitization: converts scope to lowercase, replaces spaces and underscores with hyphens, removes invalid characters.
- `GenerateCommitMessageTool` (`generate_commit_message`): exposes commit message generation to the agent.
- Integration tests with real git operations in temporary repositories (`GitToolIntegrationTests`).
- Unit tests for all of the above; Core coverage remains at 100% of lines and branches.

### Changed

- `summary` operation changed from `git diff --stat` to `git status --short` to include untracked files.
- Commit message validation runs before approval and git execution, rejecting invalid messages immediately.

### Documentation

- [Implementation details](../coding/m6_git_integration.md)
- [Build guide](../building/m6_git_integration.md)
- [Testing](../testing/m6_git_integration.md)

## M5 — Autonomous Coding

### Added

- Coding session with plan tracking, build and test tools, diagnostic parsers, change tracking, and completion criteria.
- Tools `update_plan`, `build_project`, `run_tests`, and `complete_task`.
- Change tracking for mutating tools, including workspace content snapshots around `run_command` and `git`, which invalidate earlier build and test results.
- `VerifiedChangesCompletionCriteria` and `MsBuildCompiledSourceEvaluator`, which require a build and a passing test run on the same target after the last change, and check that changed source files are covered by that target.
- Completion enforcement in `AgentRunner`: a final answer is rejected while completion criteria are unmet.
- `AgentRunnerFactory.CreateForCoding`, `AgentToolRegistryFactory.CreateForCoding`, and `CodingSystemPromptBuilder`.
- Unit tests for all of the above and three `RealDotnet` integration tests (build repair, test repair, and production-code repair against an unchanged acceptance test); Core coverage reaches 100% of lines and branches.

### Changed

- `AgentRunner` now requires completion criteria and a coding session when created for coding.
- `ProcessCommandRunner` disables MSBuild node reuse and the shared compilation server, and stops a command after five minutes with exit code `-1`.
- `ProjectInfo` and `ProjectParser` provide the project data needed by the coding workflow.

### Known limitations

- Live-model end-to-end verification of autonomous coding is deferred until the desktop application is complete.
- Solution targets with changed source files are rejected because active project configurations are not resolved yet.
- Project references are followed only when both projects have the same single target framework; complex reference graphs and multi-targeted references keep completion unmet.
- Evaluated compile items may differ from compiler inputs modified by build targets, and passing tests cannot prove all task requirements.

### Documentation

- [Implementation details](../coding/m5_autonomous_coding.md)
- [Build guide](../building/m5_autonomous_coding.md)
- [Testing](../testing/m5_autonomous_coding.md)

## M4 — Repository Intelligence

### Added

- Repository scanning, solution and project detection, dependency discovery, source-tree summaries, and test-project detection.
- Git analysis and initial Roslyn-based C# type summaries, combined into a structured `RepositoryInfo`.
- `analyze_repository` tool and `AgentToolRegistryFactory`, making repository analysis available to the agent within its workspace.
- Configurable C# analysis limit through `RepositoryAnalysisOptions` (500 files by default).
- Repository analysis and tool integration tests; Core coverage reaches 100% of lines and branches with generated code excluded.
- `Microsoft.CodeAnalysis.CSharp` 5.0.0 for syntax analysis.

### Changed

- `coverlet.runsettings` also excludes code marked with `GeneratedCodeAttribute` or `CompilerGeneratedAttribute`.

### Documentation

- [Implementation details](../coding/m4_repository_intelligence.md)
- [Build guide](../building/m4_repository_intelligence.md)
- [Testing](../testing/m4_repository_intelligence.md)

## M3 — Agent Execution Loop

### Added

- Agent loop: `AgentRunner` implements `IAgentRunner` and runs the task through reason, tool selection, tool execution, observation, and repeat until completion.
- Text-based tool-call protocol: `SystemPromptBuilder`, `ToolCallParser`, `ToolCallParseResult`, and `ToolResultFormatter`.
- Execution state and events: `AgentExecutionState`, `AgentEvent`, and `AgentEventKind`.
- Iteration limits and failure handling through `AgentOptions` (`MaxIterations`, `MaxConsecutiveFailures`), with `AgentStatus.IterationLimitReached`.
- Cancellation support through `CancellationToken`.
- Execution logging through `IAgentLogger` and `NullAgentLogger`.
- Agent models and abstractions grouped under `Models/Agents` and `Abstractions/Agents`.
- Unit tests for all of the above, with branch coverage at 100% for `MTPR.Agent.Core` source (generated code excluded).
- Integration test `AgentRunnerIntegrationTests`: a multi-step task with real file tools in a temporary workspace.
- `coverlet.runsettings`: excludes generated code under `obj/` from the coverage report.

### Changed

- `AgentResult` includes `Iterations` (defaults to `0`).
- Private `const` fields across the solution use camelCase without an underscore.
- CI test step and the M2 testing guide use `coverlet.runsettings` for coverage.

### Documentation

- [Implementation details](../coding/m3_agent_execution_loop.md)
- [Build guide](../building/m3_agent_execution_loop.md)
- [Testing](../testing/m3_agent_execution_loop.md)

## M2 — Tool System

### Added

- Tool abstraction: `ITool`, `ToolDefinition`, `ToolCall`, `ToolResult`, and `ToolStatus`.
- `ToolRegistry` and `ToolExecutor` with JSON schema argument validation.
- Execution restrictions: `WorkspacePathPolicy`, `CommandAllowListPolicy`, `IApprovalService`, and `ProcessCommandRunner` (no shell).
- Tools: `read_file`, `write_file`, `list_directory`, `search_files`, `run_command`, and `git` (status, diff, log, add, commit).
- Unit tests for all of the above, with line and branch coverage at 100% for `MTPR.Agent.Core`.

### Documentation

- [Implementation details](../coding/m2_tool_system.md)
- [Build guide](../building/m2_tool_system.md)
- [Testing](../testing/m2_tool_system.md)

## M1 — LLM Integration

### Added

- Provider-independent LLM abstraction in `MTPR.Agent.Core`: `ILanguageModel`, `LanguageModelRequest`, `LanguageModelResponse`, `LanguageModelChunk`, `Conversation`, `ChatMessage`, `TokenUsage`, `FinishReason`, and `LanguageModelException`.
- Conversation context with optional system instructions.
- Completion and streaming (`CompleteAsync`, `StreamAsync`) for all providers.
- Shared OpenAI chat completions implementation (`OpenAiProtocol`).
- Providers: GapGPT, OpenAI, OpenAI-compatible (including local models such as Ollama, LM Studio, and llama.cpp), Anthropic, and Google Gemini.
- Unit tests for Core and every provider, with branch and statement coverage at 100% for the merged Core, GapGpt, and OpenAiCompatible projects.

### Changed

- `coverlet.collector` is referenced once in `Mtpr.TestUtilities`.

### Documentation

- [Implementation details](../coding/m1_llm_integration.md)
- [Build guide](../building/m1_llm_integration.md)
- [Testing](../testing/m1_llm_integration.md)

## M0 — Project Foundation

### Added

- .NET 10 solution (`MTPR.Agent.slnx`) with shared `Directory.Build.props`, `Directory.Packages.props`, and `.editorconfig`.
- `MTPR.Agent.Core` with the initial abstractions: `IAgentTask`, `IAgentRunner`, `AgentTask`, `AgentResult`, and `AgentStatus`.
- Test infrastructure: `MTPR.Agent.Core.Tests` (xUnit v3, AwesomeAssertions, NSubstitute) and the shared `Mtpr.TestUtilities` base classes `UnitTest` and `IntegrationTest`.
- Continuous integration workflow that builds and tests on Ubuntu, Windows, and macOS.
- Apache License 2.0 (`LICENSE`, `NOTICE`).
- Initial documentation structure, README, roadmap, and commit guide.

### Documentation

- [Implementation details](../coding/m0_project_foundation.md)
- [Build guide](../building/m0_project_foundation.md)
- [Testing](../testing/m0_project_foundation.md)
