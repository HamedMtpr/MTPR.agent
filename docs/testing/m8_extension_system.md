# M8 — Extension System: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of the extension system establish. They are written at three levels:

- **Rule scenarios** check one rule with extensions that live in memory, so that every step can be made to fail. Time limits are measured with a clock that the test advances, so no scenario depends on the speed of the machine.
- **Integration scenarios** compile extensions during the test, install them on disk, and run them through the real discovery, loading and tool execution.
- **The end-to-end scenario** builds an extension outside the solution with the real SDK and runs the coding agent as it is assembled in production. Only the model is scripted.

How to run the tests and measure coverage is described in the [testing index](index.md).

## Manifest

- A complete manifest is read with every property. A manifest without the optional properties gets an empty description and no settings schema.
- Semantic versions with pre-release and build parts are accepted.
- Text that is not JSON, a repeated property, a manifest that is not an object, a missing required property, an unknown property and a property of the wrong type are rejected.
- An identifier outside the allowed form, an empty name, a version that is not semantic, an unsupported API version, an empty assembly and an empty entry type are rejected.
- Every problem of a manifest is reported at once.

## Names

- Identifiers are lower-case words of letters and digits that are separated by single underscores, up to the length limit.
- A tool name is accepted only in the namespace of its extension and up to the length limit.
- An identifier cannot contain the separator between the namespace and the tool name.
- No built-in tool uses that separator, so an extension tool can never take the name of a built-in tool.

## Discovery

- Every folder with a manifest is found, in ordinal order. Folders without a manifest and files are ignored.
- Directories are read in the given order, and a missing directory is skipped.
- An identifier that is used twice keeps the first extension and rejects the second.
- An invalid manifest, a manifest that is too large and a manifest that cannot be read are rejected, and the other extensions are still found.
- Discovery stops when it is cancelled, before a folder is read and while its manifest is read.

## Configuration

- The enabled flag and the settings of each extension are read. An entry without them is enabled and has empty settings.
- A document without extensions configures nothing.
- Text that is not JSON, a repeated extension and an invalid structure are rejected.
- The options keep the given directories, limits and clock, use defaults otherwise, and reject blank directories, limits that are not positive and time limits outside the allowed range.

## Start

- A started extension is reported as active with its tools, and its tools are exposed to the agent.
- The extension receives its manifest, folder, settings, the workspace root and the services of the built-in tools. Without configuration its settings are an empty object.
- An approval request of an extension is shown with the name of the extension.
- A disabled extension is not loaded.
- A rejected manifest is reported under the name of its folder.
- A failing discovery is logged, and the agent continues without extensions. A cancelled discovery cancels the start.
- An extension inside the workspace is not loaded, at the workspace root and below it. An extension around the workspace is not loaded either when its manifest names an entry assembly in the workspace. The path comparison is checked on its own for paths at, below, next to and above a root.
- Settings that match the schema of the manifest start the extension. Settings that do not match, and a schema that cannot be evaluated, fail the start before the code is loaded.
- A failure while loading is reported with its reason.
- An extension that throws, or does not respond within the time limit, is reported as failed and its code is released. It is not asked to stop.
- Code whose loading finishes after the time limit is released at once.
- A failing extension does not prevent the next one from starting.
- Cancellation during a start releases that extension, leaves the earlier ones active for disposal, and does not start the later ones. Cancellation wins over a failure that happens at the same time.
- The extensions of a manager cannot be started twice, and unusable host services are rejected.

## Contributions

- An extension without contributions is accepted.
- Every tool is guarded, and a call reaches the tool of the extension.
- The agent keeps the definition as it was at the start, even when the extension changes it or releases its schema afterwards. A missing description becomes empty.
- Tools that change the workspace are listed.
- The extension is rejected, stopped and released when it returns no contributions, no tool list, no context provider list, a missing tool, a tool without a definition, a tool outside its namespace, a tool without a name, a tool that is contributed twice, a schema that is not an object, no schema, a schema that cannot be evaluated, or a missing context provider.
- Contributions that cannot be read within the time limit reject the extension.
- A rejection is reported even when stopping the rejected extension fails too.

## Guarded tools

- The result of the tool is returned for the call of the agent.
- A tool that returns nothing fails the call.
- A tool that exceeds the time limit fails the call with a message that the work may still be running.
- A policy violation and a timeout that the tool reports itself are passed on to the executor.
- Cancellation by the caller is passed on although the tool ignores it.
- After the extension was stopped, the tool rejects calls and keeps its definition.

## Time limits and cancellation

- A call returns its result, runs an action without a result, and passes a failure on.
- A call that honours cancellation times out and is told to stop through its token.
- The caller keeps waiting until the limit passes exactly, and is then released although the call ignores the token or blocks its thread.
- The system clock measures the limit when no other clock is given.
- Cancellation by the caller releases the caller and tells the call to stop. A call is not started when the caller already cancelled.
- A cancellation that the call reports itself is passed on.
- A call that returns no task fails.

## Context

- The sections of every extension are collected in order, attributed to their extension, and logged with their sizes.
- Nothing is returned and nothing is logged without sections, or before the extensions were started.
- Titles are reduced to one line and to the length limit without splitting a character pair. A missing or blank title gets the default title. Sections without text are skipped.
- Context beyond the limit of one extension is cut and marked, later sections of that extension are omitted, and the next extension is unaffected.
- Context beyond the limit of all extensions together is cut for the extension that reaches it and omitted for the following ones.
- A character pair is not split when context is cut.
- A provider that throws, does not respond, returns nothing or returns a missing section is reported. Sections before the failure and the context of other providers are kept.
- Cancellation stops the collection without reporting a failure.
- The context is rendered with an introduction and one headed section per entry, for the description of the task. Without sections nothing is rendered.

## Stop

- Extensions are stopped in the reverse order of their start, and their code is released.
- After the stop, a tool that the agent still holds rejects calls, and no tools or context are offered.
- An extension that fails to stop, or does not stop in time, is reported, and its code is released anyway. The other extensions are stopped normally.
- A failure to release the code is reported. When stopping and releasing both fail, the first error is reported.
- Disposing twice stops every extension once.
- Extensions that never started are left alone.

## Loading

- The entry object is created in a load context of its own that can be unloaded.
- A library next to the entry assembly is loaded for the extension.
- Two extensions that bring different versions of the same library each use their own version.
- An extension that brings its own copy of the API assembly still uses the API of the host.
- The files of a loaded extension are not locked: its folder can be deleted while its code keeps working.
- Debug symbols next to the assembly are used, and loading works without them.
- A missing entry type, an abstract entry type, a type that does not implement the extension interface, a constructor that throws and a missing parameterless constructor are rejected with the cause.
- A missing assembly, an assembly outside the extension folder and a file that is not an assembly are rejected.
- Releasing starts the unloading once, and the code is collected when nothing refers to it.

## Agent integration

- The tools of extensions are registered after the built-in tools, in the general and in the coding registry.
- In the coding registry only the tools that change the workspace are wrapped. A read-only tool keeps the build result, and a changing tool discards it and records the files it changed, whatever its arguments are.
- Change tracking can ignore a path argument and then finds the changes in the workspace.
- A tool whose schema cannot be evaluated fails the call without running the tool.
- The runner appends the context to its instructions, keeps the instructions unchanged without context, and builds the context after the run was logged as started.
- A run that is cancelled while the context is built ends as cancelled. A failure of the context builder is passed on.
- The coding runner that the factory assembles offers the tool and the context of an extension in its instructions, after the coding workflow.

## Integration scenarios

- **An installed extension adds a tool and context.** The extension is compiled, installed and configured. The agent calls its tool through the registry and the executor, the settings reach the extension, the arguments are validated against the schema of the tool, and the context names the task.
- **Unusable extensions are reported and do not stop the others.** A broken manifest, a missing assembly, an extension that cannot start and a disabled extension are installed next to a working one. Each one is reported with its reason, and the tool of the working extension is called.
- **Extensions use the library version they brought along.** Two installed extensions with different versions of one library report their own version through the agent.
- **An extension inside the workspace is not loaded.** No load context is created for it, and none for an extension whose entry assembly lies in a workspace inside its folder.
- **A disposed manager releases the code while the agent still holds the tools.** The tool is called, the manager is disposed, the code is collected, and the registry still lists the tool, which now rejects calls.

## End-to-end scenario

**A separately built extension generates code that the agent verifies and reviews before completion.**

- The extension consists of two projects that are created in a directory outside the solution: the extension and a library of its own. They are built with the real SDK against the API assembly only. The build output and the manifest are the installed extension, and the API assembly is not part of it.
- The workspace is a real Git repository with a project and its tests.
- The host starts the extension with settings that match the schema of its manifest, and composes the coding agent through the production factory.
- The instructions of the model contain the tool and the context of the extension.
- The scripted model builds the project, lets the extension generate an operation and its test, and tries to complete. The extension asks for approval under its name and changes the files. Completion is rejected because the change discarded the earlier build.
- After a real build, a real test run with coverage and a review by the independent reviewer, who sees the generated code, completion is accepted.
- Stopping the extensions marks the extension as deactivated.

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The coverage gate in CI fails below these values.
