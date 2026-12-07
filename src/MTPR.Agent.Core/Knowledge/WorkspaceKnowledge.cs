using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// The knowledge tools, the knowledge context and the run journal of one workspace.
/// Keep one instance for a workspace and pass it to every runner, so that the indexes are reused between runs.
/// </summary>
/// <param name="tools">The tools that search the knowledge.</param>
/// <param name="contextBuilder">Adds the knowledge for a task to the instructions of its run.</param>
/// <param name="runJournal">Stores the outcome of every run, or <see langword="null"/> when the agent has no memory.</param>
public sealed class WorkspaceKnowledge(
    IReadOnlyList<ITool> tools,
    IContextBuilder contextBuilder,
    IRunJournal? runJournal) : IWorkspaceKnowledge
{
    /// <inheritdoc />
    public IReadOnlyList<ITool> Tools { get; } = tools ?? throw new ArgumentNullException(nameof(tools));

    /// <inheritdoc />
    public IContextBuilder ContextBuilder { get; } = contextBuilder ?? throw new ArgumentNullException(nameof(contextBuilder));

    /// <inheritdoc />
    public IRunJournal? RunJournal { get; } = runJournal;
}
