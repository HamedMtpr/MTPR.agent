using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Hosting;

/// <summary>
/// What a session is opened with: its workspace, the settings of its runs, the knowledge of the workspace and the place of its checkpoints.
/// </summary>
public sealed class SessionOptions
{
    /// <summary>
    /// Gets the root of the workspace that the runs of the session work in.
    /// </summary>
    public required string Workspace { get; init; }

    /// <summary>
    /// Gets the settings that every run reads when it starts.
    /// </summary>
    public required ISessionSettings Settings { get; init; }

    /// <summary>
    /// Gets the knowledge of the workspace: the directories of its documentation and the file of its memory.
    /// Without it the runs have no knowledge tools and no memory.
    /// </summary>
    public KnowledgeOptions? Knowledge { get; init; }

    /// <summary>
    /// Gets the directory that keeps the checkpoints of the engineering tasks. It lies outside of the workspace.
    /// Without it the session runs no engineering tasks.
    /// </summary>
    public string? CheckpointDirectory { get; init; }
}
