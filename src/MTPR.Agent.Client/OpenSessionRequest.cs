namespace MTPR.Agent.Client;

/// <summary>
/// A request to open a session on a workspace.
/// </summary>
/// <param name="Workspace">The workspace, an absolute path on the machine of the service.</param>
/// <param name="Knowledge">The knowledge of the workspace; without it the runs have no knowledge tools.</param>
/// <param name="Checkpoints">The directory of the checkpoints of the engineering tasks; without it the session runs no engineering tasks.</param>
public sealed record OpenSessionRequest(string Workspace, KnowledgeRequest? Knowledge = null, string? Checkpoints = null);
