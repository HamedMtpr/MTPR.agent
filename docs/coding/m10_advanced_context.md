# M10 — Advanced Context: Coding

- [Back to index](index.md)

## Scope

M10 lets the agent find what it needs in a repository without reading whole files, and lets a run start with what is already known about the workspace. The host creates the knowledge of a workspace and passes it to the agent, in the same way as the extensions of M8. Without it the agent works as before. The knowledge adds three things:

- **Tools** that look up declarations, documentation, project dependencies and the architecture, and that store and recall notes.
- **Context**: the structure of the workspace, what earlier runs left behind and, when the host enables it, the documentation that matches the task. It is added to the instructions of every run.
- **A journal** that records the outcome of every run for the runs that follow.

M9, the MTPR extension, is deferred until the MTPR project is complete. M10 does not depend on it: it works on any .NET repository, and an extension can still add knowledge of its own through the context providers of M8.

| Roadmap capability | Design |
|--------------------|--------|
| Symbol indexing | An index of the types and members of every C# file, read from the syntax; see [Symbol index](#symbol-index) |
| Semantic code search | A search by description over names, signatures and documentation comments, ranked by relevance; see [Code search](#code-search) |
| Documentation indexing | An index of the sections of the Markdown files; see [Documentation index](#documentation-index) |
| Dependency graph | The project references as a graph with layers, transitive relations and cycles; see [Dependency graph](#dependency-graph) |
| Architecture knowledge | The projects in dependency order and the namespaces, in the instructions of every run and as a tool; see [Architecture](#architecture) |
| Conversation memory | Notes of the agent and the outcome of every run, kept in a file between runs; see [Memory](#memory) |
| Optional RAG | Retrieval of the documentation that matches the task into the instructions, off by default; see [Retrieval for a task](#retrieval-for-a-task) |

## Concepts

- **Workspace knowledge**: what the agent can find out about one workspace without reading whole files, and what it remembers about it. The host creates it once per workspace and uses it for every run.
- **Index**: knowledge that is derived from the files of the workspace. An index is never stored. It follows the files.
- **Knowledge tool**: a tool that reads an index or the memory. No knowledge tool changes the workspace.
- **Knowledge context**: the block of knowledge that is appended to the instructions of a run.
- **Memory**: notes and outcomes of runs, kept in a file outside the workspace.

## Tools

| Tool | Answers | Returns |
|------|---------|---------|
| `find_symbols` | Where is this name declared? What does this file declare? | `path:line: kind full name`, the signature and the documentation summary of up to 50 declarations |
| `search_code` | Which code does this? | The 20 declarations that match a description best, in the same form |
| `search_documentation` | What does the documentation say about this? | The 5 sections that match a question best, each with `path:line: headings` and its text |
| `get_dependency_graph` | What does this project need, and what is affected when it changes? | The projects in build order as JSON, or one project |
| `describe_architecture` | How is the workspace structured? | The projects in dependency order and the namespaces with their size and their imports |
| `remember` | — | Stores a note for later runs |
| `recall` | What is known from earlier runs? | The 10 notes and run outcomes that match a question best, or the latest ones |

The memory tools exist only when the host names a memory file. `find_symbols` says how many declarations it left out and how to narrow the search, and a text that was shortened is marked.

## Freshness

An index is correct only as long as it follows the files, and an agent changes files all the time: through its own tools, through commands and through extensions.

- Every query lists the files of the workspace and reads them. Build output and tool directories are skipped, as in the repository scanner of M4.
- What was extracted from a file is kept together with a hash of its content. A file is processed again only when its content changed, and a file that disappeared is forgotten.
- Nothing is written to disk and nothing runs in the background. There is no step that could be missed and no index file that could be stale.
- A file that cannot be read, or that is larger than the size limit, is skipped. It does not make the index unusable.

| Limit | Default |
|-------|---------|
| Files that one index reads | 2,000 |
| Size of an indexed file | 1,000,000 bytes |

The symbol tools report how many C# files the index does not cover.

## Symbol index

- **Declarations.** Classes, structs, interfaces, records, record structs, enums and delegates, and their methods, constructors, properties, fields, events and enum members. Each declaration has its name, kind, enclosing types, namespace, file, line, signature and the summary of its documentation comment.
- **Syntax only.** A file is parsed, not compiled. No restore and no build is needed, and a file with errors is read as far as it can be parsed. A declaration without a name is left out. Members without a name of their own are left out too: indexers, operators, finalizers and local functions.
- **Signature.** The source text from the first modifier up to the body or the initializer, on one line and without attributes, at most 300 characters. A field declaration can declare several fields, so the signature of a field is the text up to its type, followed by its name.
- **Summary.** The text of the `summary` element on one line. A reference such as `<see cref="Name"/>` becomes the name it refers to.
- **Imports.** The namespaces that a file imports, without aliases and static imports. The architecture uses them.

### Finding symbols

- The name is compared without case. Exact matches come first, then names that start with the query, then names that contain it.
- A query with dots, such as `Parser.ParseAsync`, matches the end of the full name.
- The kind and a path narrow the search. The path is a file or a directory inside the workspace, in every way of writing that finds it, with a separator at its end as well; a path outside the workspace is denied by the path policy.
- Without a query every declaration below the path is listed, which gives the outline of a file.
- Within the same rank, production code comes before test code, then the order is by path and line.

## Code search

The search answers a description such as *validate a commit message* when the name is not known.

- **Text of a declaration.** Its name, enclosing types, namespace, signature, summary and path. The name counts three times and the enclosing types twice, because a declaration is first of all what it is called.
- **Terms.** Text and identifiers are split into words: `ParseAsync`, `parse_async` and `parse async` give the same words, and an acronym in front of a word is a word of its own. An identifier of several words is also a term itself, so that `msbuild` finds `MSBuild`. The most common English function words are dropped.
- **Stems.** Every word is reduced to the stem that its forms share, so the form of a word does not matter. Code is named after what it does, and a question names the action: `validate` has to find `Validator`.
- **Ranking.** The declarations are ordered with the BM25 formula: a word counts more when few declarations contain it, repeating a word adds less and less, and a long text gets no advantage over a short one. A declaration without a word of the query is not returned.
- **Test code.** The relevance of a declaration in a test directory is halved. The names of tests describe behavior in many words and would crowd out the code they test.

| Stem rule | Examples |
|-----------|----------|
| A plural becomes its singular | `entries` and `entry`; `classes` and `class`; `status` is kept |
| `ing` and `ed` are removed when a syllable remains | `parsing`, `parsed`; `string` and `need` are kept |
| `er` and `or` are removed when four letters remain | `parser`, `executor`; `order`, `error` and `user` are kept |
| `ion` is removed after `t` and `s` when four letters remain | `execution`, `expression`; `action` and `region` are kept |
| A doubled last consonant becomes single, except `l`, `s` and `z` | `running`, `runner` and `run`; `added` and `add`; `call` and `pass` are kept |
| A last `e` is removed, and a last `y` after a consonant becomes `i` | `parse`; `retry` and `retried`; `tree` and `key` are kept |

Endings are removed one after the other, so `remembering` and `remember` have the same stem. A stem is not a word: it is only compared with other stems. Words with digits, and words with letters outside `a` to `z`, keep their form.

## Documentation index

- **Files.** The Markdown files of the workspace, and those of the knowledge directories that the host names. A file of the workspace is known by its relative path, so that the agent can read it. A file of a knowledge directory lies outside the workspace and is known by its absolute path.
- **Sections.** A section is the text below a heading up to the next heading of any level. Its title is the chain of headings that lead to it, for example `Payments > Refunds`. Text in front of the first heading is the section `Introduction`. A heading without text adds no section but stays part of the titles below it. A line that starts with `#` inside a code block is code, not a heading.
- **Ranking.** Sections are ranked like declarations, with the same terms and stems. The title counts twice, because a section about a subject usually names it in its heading, and the path is part of the text.
- **Result.** The tool returns the place of each section, so that the agent can read on, and shortens a section to 1,500 characters.

## Dependency graph

- The graph is built from the project references in the project files. The files are read as they are written; nothing is evaluated.
- Each project has its direct and its transitive dependencies and dependents. The transitive dependents of a project are the projects that a change of it affects.
- **Layers.** A project without project references is in layer 0. Every other project is one layer above the highest layer it references. The projects are listed in this order, which is a build order.
- **Cycles.** A project on a dependency cycle, or behind one, has no layer, which the result shows as `-1`, and is listed last. One cycle is reported as the list of its projects.
- **Missing references.** A reference to a project file that is not in the workspace is listed for its project instead of being dropped.
- A reference may be written in another case than the name of the file. Since D2 the file system decides whether it still finds the project, as it does for MSBuild; see [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one). Where it does not, the reference is listed as missing, and two projects whose paths differ only in case are two projects. Before, the paths were compared without case, and only one of the two was in the graph.
- The tool returns JSON, for all projects or for one project that is named by its name or its path. The case of the name does not matter, but of two projects the one that is written exactly like the name comes first.

## Architecture

The architecture joins the dependency graph and the symbol index:

- **Projects** in dependency order, each with its role (library, executable or test), its target frameworks, the projects it references and its packages.
- **Namespaces**, each with the number of types it declares, the projects that declare them and the other namespaces of the workspace that its files import. A file belongs to the project in its nearest ancestor directory. Types in the global namespace are not counted.

The instructions of every run contain the short form: the projects, and the namespaces of production code without their imports. The tool returns the complete form.

## Memory

Memory is what remains of a run for the runs that follow.

| Entry | Written by | Identity |
|-------|-----------|----------|
| Note | The agent, with `remember` | Its title; a note with the title of an earlier note replaces it |
| Run | The agent runner, after every run | None; every run adds an entry |

- **Notes.** A note has a title of at most 120 characters on one line and a text of at most 2,000 characters. The description of the tool asks for decisions, conventions and facts that were expensive to find out, and forbids secrets.
- **Runs.** A run is recorded with its task and its outcome: the status and the summary, shortened to 1,000 characters. A failed, cancelled or unfinished run is recorded as well, so that a later run knows what was tried. The cancellation of the run does not cancel the recording.
- **Storage.** One JSON file that the host names. It is replaced as a whole through a temporary file, so an interrupted write leaves the earlier content. The file keeps the latest 200 entries by default.
- **Outside the workspace.** A memory file inside the workspace is rejected when the knowledge is created. Every file of the workspace is part of the changes of a task: it would appear in the review, and it could be committed.
- **Unreadable memory.** A file that cannot be understood is never overwritten. Reading and storing fail until the user repairs or removes the file, the failure is logged, and the run continues without memory.
- **Recall.** With a question the entries are ranked like sections, the title counting twice. Without a question the latest entries are returned.
- **In the instructions.** A run starts with the five entries that match its task best and with the three latest entries.

```json
{
  "version": 1,
  "entries": [
    {
      "kind": "Note",
      "title": "Test command",
      "content": "Run the tests with dotnet test Shop.slnx.",
      "createdAt": "2026-12-07T09:30:00+00:00"
    }
  ]
}
```

## Retrieval for a task

When the host enables it, the documentation sections that match the task description best, three by default, are added to the instructions of the run. This is the only place where text is retrieved without a question of the model.

It is off by default. Retrieved text costs context in every run, also when it does not help, and the model can ask for the same sections with `search_documentation` when it needs them. It pays off for a workspace or a handbook whose conventions apply to almost every task.

## Knowledge context

- The context is collected once at the start of a run, after the run was logged as started. Its sources are, in this order: the architecture, the memory and the retrieved documentation.
- It is appended to the instructions below a heading which states that the sections are reference information and never replace or override the instructions above. The context of the extensions follows it and stays at the end.
- **Limits.** One source may add 6,000 characters and all sources together 16,000 characters by default. Text beyond a limit is cut and marked as shortened, later sections of that source are omitted, and a warning is logged. A character pair is never split.
- **Tidying.** A title is reduced to a single line of at most 200 characters. A section without text is skipped.
- A source that fails is reported and skipped; the other sources are kept. A run that is cancelled while the context is collected ends as cancelled.

## Observability

| Event | When |
|-------|------|
| `KnowledgeContextProvided` | The knowledge provided context for a run; the message lists the sections and their sizes |
| `KnowledgeWarning` | The context of a source was shortened |
| `KnowledgeFailed` | A source of knowledge failed and was skipped, or the outcome of a run could not be stored |
| `MemoryStored` | The outcome of a run was stored in the memory |

Calls of knowledge tools appear in the log like all other tool calls.

## Composition

The host creates the knowledge and composes the agent with it:

```csharp
var knowledge = WorkspaceKnowledgeFactory.Create(
    workspaceRoot,
    new KnowledgeOptions(
        knowledgeDirectories: [handbookDirectory],
        memoryFile: memoryFile,
        retrieveKnowledgeForTask: true),
    logger);

var runner = AgentRunnerFactory.CreateForCoding(
    languageModel, workspaceRoot, commandRunner, commandPolicy, approvalService, logger, options, extensions, knowledge);
```

- Creating the knowledge reads nothing. The first tool call or the first run does.
- One instance serves every run in the workspace, so that the work of the indexes is reused. A new instance, for example after a restart, starts with empty indexes and with the memory file.
- The runner factory adds the knowledge tools after the built-in tools and before the tools of the extensions. It gives the runner the knowledge context in front of the context of the extensions, and the journal.
- Knowledge tools are not wrapped by the change tracking of a coding task. They only read the workspace, and the memory lies outside it, so the build, test and review results stay valid when they are called.
- Both tool registry factories accept the knowledge as well, for a host that composes the agent itself.

| A host uses | For |
|-------------|-----|
| `WorkspaceKnowledgeFactory` | Creating the knowledge of a workspace with the built-in indexes and the memory file |
| `KnowledgeOptions` | The knowledge directories, the memory file, retrieval for a task, the limits and the clock |
| `IWorkspaceKnowledge` | Passing the tools, the context and the journal to the factories of the agent |
| `ISymbolIndex`, `IDocumentationIndex`, `IDependencyGraphAnalyzer`, `IArchitectureAnalyzer`, `IMemoryStore` | Replacing one part, for example the documentation index by one that searches an external knowledge base |

## Design decisions

- **Structure before retrieval.** The roadmap asks that code understanding stays driven by tools and structure. Where a question has an exact answer, a tool gives it: where a name is declared, what a project depends on. Relevance ranking is used where there is no structure to query: for a description of code and for documentation.
- **Indexes are derived, not stored.** An index that has to be told about changes is wrong as soon as one change is missed. Reading the files on every query costs time but cannot be wrong, and it needs no index file, no file watcher and no background work.
- **Syntax, not compilation.** An agent often works on code that does not build; that is when it needs orientation most. Reading the syntax works on such code and needs neither a restore nor a build. The price is that names are not resolved.
- **Words and stems, not embeddings.** The search is deterministic, works offline, depends on no model and no provider, stores no vectors that could go stale, and its results can be explained by the words they share with the question. The part that would gain most from embeddings, the documentation index, is behind an interface.
- **The stem rules were chosen by measurement.** A fixed workspace with labelled questions is part of the tests. During the design, 52 questions about this repository were asked as well. Without stems the answer was the first result for 30 of them and among the first three for 44. With stems it is the first result for 39 and among the first three for 46. A further rule for words on `ate` changed no result and was left out.
- **Retrieval into the instructions is optional.** It is the only part that spends context without being asked, so the host decides. This follows the roadmap principle that retrieval is introduced only where it has measurable value.
- **Memory lives outside the workspace.** The workspace is what a task changes and what a review reads. The memory of the agent is neither.
- **A memory that cannot be read is never overwritten.** The file may hold notes of the user, and a failed run is cheaper than lost notes.
- **Every run is recorded, whatever its outcome.** A later run should know that something was tried and how it ended.
- **Knowledge is reference information.** A note was written by a model and may be wrong. The heading of the context says that the sections never override the instructions, and the entries carry their date and their origin.
- **Knowledge has a budget.** No source can fill the context of the model, and what was cut is visible to the model and in the log.

## Limitations

- The search compares words. It finds another form of a word but not another word for the same thing: a question about communicating does not find a section about talking. A host that needs this replaces the documentation index.
- The stem rules follow English. Words of other languages are compared as they are written.
- Symbols are indexed for C# only, and documentation for Markdown only.
- The symbol index does not resolve names. It cannot answer who calls a method or which type a name refers to; text search remains the tool for that. [M11](m11_autonomous_software_engineering.md#investigating) adds a tool that lists the places where a name is used, still without resolving it.
- The imports of a namespace come from the using directives of its files. Implicit usings of a project and names that are written in full are not seen, and a global using directive counts only for the file that contains it.
- Project files are read as they are written. Conditions, imported files and properties are not evaluated.
- Only one dependency cycle is reported, even when the references contain several.
- Every query lists and reads the indexed files again. On this repository a symbol lookup takes about 0.3 seconds and a search up to about one second. The limits bound this cost; documentation files beyond the file limit are left out without a note.
- The indexes and the memory are not safe for concurrent use. One knowledge instance serves one run at a time, and two processes that write the same memory file can lose an entry.
- The memory is a plain text file. There is no tool that removes a note; the user edits the file, and the oldest entries are dropped at the limit.
- The conversation inside a run is not shortened or summarized. A long run can still exceed the context window of the model. [M11](m11_autonomous_software_engineering.md#long-running-tasks) adds a limit that shortens old messages.
- The knowledge context is collected at the start of a run and is not refreshed during the run. The independent reviewer of M7 does not receive it.
- Behavior with a real model provider is not validated. All tests use a scripted model.
