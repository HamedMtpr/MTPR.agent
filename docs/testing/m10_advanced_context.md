# M10 — Advanced Context: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of the workspace knowledge establish. They are written at four levels:

- **Rule scenarios** check one rule on declarations, sections, projects and memory entries that the test supplies, with a clock that the test sets. Rules that read files run on a temporary directory.
- **Integration scenarios** create a workspace on disk, create its knowledge as a host does, and call the knowledge tools through the tool registry and the tool executor of the agent.
- **The quality scenarios** ask labelled questions about a fixed workspace and measure where the answer appears in the results.
- **The end-to-end scenario** runs the coding agent as it is assembled in production on a real project, and then a second agent that knows the first one only through its memory. Only the model is scripted.

How to run the tests and measure coverage is described in the [testing index](index.md).

## Words and stems

- Text is split into lower-case words at every character that is neither a letter nor a digit.
- An identifier is split into its words at a change of case and behind an acronym, and it is also kept as one term.
- Common function words are dropped, also inside an identifier. A word that merely contains one is kept. Single characters are dropped.
- Words of other scripts are kept as they are, and a text without words gives no terms.
- The forms of a word have one stem: the plural, the forms on `ing` and `ed`, the name of what performs the action on `er` and `or`, and the name of the action on `ion`.
- A form that doubles the last letter of the word, or replaces its last letter, has the stem of the word.
- Several endings are removed one after the other.
- A word that only looks like another form keeps its ending, such as a short word, a word on `ss` or `us`, and a word without a syllable in front of the ending.
- Different words keep different stems.
- A word with digits, a word of another script and an empty word are returned unchanged.

## Relevance ranking

- Only texts that contain a word of the question are returned.
- A text that matches more words comes first, a rare word counts more than a common one, and of two texts that contain a word once the shorter one comes first.
- Equally relevant texts keep their given order.
- Singular and plural match, the words inside an identifier match, and an identifier matches whether it is written as one word or by its words.
- The relevance is multiplied by the weight of a text.
- At most the requested number of texts is returned. A question without words, an empty list and texts without words return nothing.

## Symbol index

- Every kind of declaration is listed with its name, its line, its enclosing types and its namespace, including nested namespaces and nested types.
- The signature is the declaration without its body, its initializer and its attributes, on one line. A signature that is too long is shortened.
- The summary of a documentation comment is read on one line, and a reference inside it becomes the name it refers to.
- The imported namespaces of a file are listed without aliases and static imports.
- A declaration without a name, and members without a name of their own, are left out. An empty file has no declarations.
- The C# files of a workspace are indexed, other files and build output are not.
- The index follows a file that was added, changed or deleted.
- Files beyond the file limit, files over the size limit and files that cannot be read are counted, and the others are still indexed.
- What was extracted from a file is reused while its content is unchanged, also when a change keeps the length of the file. A file that is no longer listed is forgotten. A refresh stops when it is cancelled between two files.

## Finding symbols

- Exact matches come first, then names that start with the query, then names that contain it, and test code comes last within a rank.
- A match is shown with its place, its kind, its full name, its signature and its summary.
- A query with dots matches the end of the full name and does not match a part of a name.
- Only the requested kind is returned, and every kind of declaration can be requested.
- Without a query every declaration below a path is listed, and the outline of a file is listed in the order of its declarations.
- When there are too many matches, the first ones are shown and the rest is counted.
- The result says when files are missing from the index, and when nothing was found.
- A path outside the workspace is rejected. A path in another case finds the declarations exactly where the file system finds the file, and a separator at the end of a directory does not matter.

## Code search

- A declaration is found by the words of a description, in its name or in its documentation summary.
- Test code ranks below equally relevant production code.
- At most twenty declarations are returned.
- The result says when nothing was found and when files are missing from the index.
- A search without a query is rejected.

## Documentation index

- A text is split at its headings, and a section is titled with all headings that lead to it.
- The text in front of the first heading is a section of its own. A heading without text adds no section but stays in the titles of its subsections.
- A heading replaces the earlier headings of the same and of deeper levels.
- A heading inside a code block is code. A line that only resembles a heading is text.
- Trailing marks of a heading are not part of its title, Windows line endings are read, and an empty text has no sections.
- The Markdown files of the workspace are searched; other files and build output are not.
- Files of a knowledge directory are found under their absolute path, and a directory that does not exist is skipped.
- The index follows a documentation file that was changed.
- A heading counts more than the text below it.
- At most the requested number of sections is returned, and at most the configured number of files is read.
- A search shows the place, the headings and the text of every section, shortens a long section, and says when nothing was found.

## Dependency graph

- The projects are returned in build order with their direct and transitive dependencies and dependents and with their layer.
- A project that two paths lead to is reached once.
- A reference to a project that is not in the workspace is listed as missing.
- A cycle is reported, also when a project references itself, and its projects have no layer.
- A reference that is written in another case than the file name finds the project exactly where the file system does, and is listed as missing elsewhere. Two projects whose paths differ only in case are both in the graph, and a reference to one of them leads to this one.
- A workspace without projects gives an empty graph.
- The tool returns the whole graph, or one project by its name or its path, and names the known projects when the requested one is unknown. Of two projects whose names differ only in case it returns the one that is written like the request.

## Architecture

- Every project is described with its role and with the names of its dependencies.
- Every namespace is summarized with its number of types, its projects and the namespaces it imports. A file belongs to the nearest project, and not to one in a directory whose name differs only in case.
- The projects of a cycle are named.
- The complete form lists every namespace with its imports. The short form leaves out the namespaces of test code and the imports.
- An empty workspace, and a workspace whose only namespaces are left out, are described by nothing, and the tool then says that nothing was found.

## Memory

- A missing file means that nothing is remembered, and reading does not create it.
- Storing creates the file and its directory and keeps every property of an entry, also for a store that is created later.
- A note replaces the note with the same title, whatever the case of the title. The outcome of a run is always added and never replaces a note.
- The oldest entries are dropped beyond the limit.
- A file that cannot be understood is rejected on reading and on storing and is left exactly as it is. This covers text that is not JSON, another version, missing and empty parts, and an unknown kind of entry.
- A file that was written by hand is read.
- A note is stored with a title on one line and with the current time. A blank or too long title or text is rejected, and the longest allowed ones are accepted.
- Recalling with a question returns the matching entries, the best match first. Without a question it returns the latest entries. It says when nothing is remembered.
- Entries are shown with their date in universal time, their kind, their title and their text.
- A run is recorded with its task and its outcome, and a long task and a long summary are shortened.

## Knowledge context

- The sections of every source are rendered below an introduction, in the order of the sources, and logged with their sizes.
- Nothing is rendered and nothing is logged when no source provides text.
- A source beyond its limit is cut and marked, and a warning is logged. When all sources together exceed the limit, the later sources are cut or omitted.
- A source that fails, or returns nothing at all, is reported and skipped, and the other sources are kept.
- Cancellation is passed on without being reported as a failure.
- A title is put on one line, and a long title is shortened.
- The architecture is provided in its short form, and not at all for an empty workspace.
- The memory is provided as the entries that match the task, followed by the latest entries, and not at all when nothing is remembered.
- Retrieval provides the documentation sections that match the task, and nothing when none matches.
- The context of several builders is joined in their order, and builders without context are left out.

## Composition

- The options keep the given directories, memory file, limits and clock, make paths absolute, use defaults otherwise, and reject blank paths and limits that are not positive.
- Without a memory file the knowledge offers the search tools and no journal. With one it also offers the memory tools and the journal.
- No knowledge tool uses the separator of extension tools in its name.
- Creating the knowledge reads and writes nothing: the workspace may not exist yet, and the memory file is created by the first entry.
- The context describes the architecture, adds what was remembered, and adds matching documentation only when retrieval is enabled, up to the configured number of sections.
- A memory file inside the workspace is rejected, and so are a missing workspace root, missing options and a missing logger.

## Agent integration

- The knowledge tools are registered after the built-in tools and before the tools of extensions, in the general and in the coding registry.
- In the coding registry a knowledge tool is not wrapped, and calling it keeps the build result.
- The runner records the outcome of a run after the run was logged as completed, and logs that it was stored.
- A journal that fails is logged and does not change the outcome of the run.
- A cancelled run is recorded with a token that is not cancelled.
- Without a journal nothing is recorded.
- The coding runner that the factory assembles offers the knowledge tools after the coding tools, puts the knowledge context behind the coding workflow and in front of the context of the extensions, and records the run.

## Integration scenarios

- **The knowledge tools answer questions about a workspace.** A workspace with a library, an application, a test project and documentation is created on disk. A name leads to its declaration with signature and summary, a description leads to a method that it does not name, a question leads to the section that answers it, the graph names the projects that a change of the library affects, and the architecture lists the projects and namespaces.
- **The indexes follow the changes of the agent.** A declaration that the agent writes through its file tool is found by the next lookup, a changed signature replaces the old one, the architecture counts the new type, and a deleted file and a changed document are no longer found in their old form.
- **Memory outlives the process.** A note and the outcome of a run are stored. A second knowledge instance, which has only the memory file, recalls them by a question and by recency, and starts a run with them.
- **Arguments are validated and the search stays inside the workspace.** An unknown kind and a missing query are rejected against the schema of the tool, a path outside the workspace is denied, and an unknown project is reported with the known ones.
- **A knowledge directory outside the workspace is searched together with the workspace.** Its section is found under its absolute path, and is not found without the directory.
- **Unreadable memory is reported, kept and does not stop a run.** The context is built from the other sources and the failure is logged. Recalling, remembering and recording fail, and the file is unchanged.
- **The limits of the index are reported to the agent.** With a small file limit the lookup returns what is indexed and says how many files are missing.

## Quality scenarios

A fixed workspace contains documentation with several sections per file and code with documentation comments, next to test code that uses the same words. Every question is labelled with the section or the declaration that answers it. The questions are worded as a user asks them: they use other forms of the words than the answers do, and they name an action where the code names what performs it.

- **Documentation search finds the section that answers a question.** Every answer is among the first three results, and at least four of five answers are the first result.
- **Code search finds the declaration that a description means.** The same two requirements hold.
- **Retrieval for a task adds the answer to the instructions.** For every question as the task, the instructions of the run contain the section that answers it.

## End-to-end scenario

**The agent finds code through the indexes, and the next run starts with what was learned.**

- The workspace is a real Git repository with a library, its tests and a document with conventions. The memory file lies outside it.
- The host creates the knowledge with memory and with retrieval for a task, and composes the coding agent through the production factory.
- The instructions of the first run contain the knowledge tools, the architecture of the workspace and the convention that matches the task. Nothing is remembered yet.
- The scripted model searches the code by a description and receives the declaration. It changes the code and its tests, looks the new method up, and the index already knows it.
- After a real build, a real test run with coverage and a review by the independent reviewer, the model stores a note. The note is no change of the workspace, so the review stays valid and completion is accepted.
- The outcome of the run is stored in the memory.
- A second agent is created the next day with a new knowledge instance. Its instructions contain the outcome of the first run and the note, and it recalls the note by a question.
- The second agent answers without verifying anything, so its run does not complete. That outcome is remembered as well.

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The coverage gate in CI fails below these values.
