using MTPR.Agent.Core.Abstractions.Agents;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// What the agent can find out about a workspace without reading whole files, and what it remembers from earlier runs.
/// </summary>
public interface IWorkspaceKnowledge
{
    /// <summary>
    /// Gets the tools that search the knowledge. None of them changes the workspace.
    /// </summary>
    IReadOnlyList<ITool> Tools { get; }

    /// <summary>
    /// Gets the builder that adds the knowledge for a task to the instructions of its run.
    /// </summary>
    IContextBuilder ContextBuilder { get; }

    /// <summary>
    /// Gets the journal that stores the outcome of every run, or <see langword="null"/> when the agent has no memory.
    /// </summary>
    IRunJournal? RunJournal { get; }
}
