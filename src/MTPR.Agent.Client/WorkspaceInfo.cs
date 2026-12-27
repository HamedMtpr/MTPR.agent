namespace MTPR.Agent.Client;

/// <summary>
/// What a service knows about a workspace.
/// </summary>
/// <param name="Session">The session that is open on the workspace, whatever path it was opened with; <see langword="null"/> when none is.</param>
public sealed record WorkspaceInfo(SessionInfo? Session);
