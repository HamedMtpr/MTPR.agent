namespace MTPR.Agent.Client;

/// <summary>
/// An open session of a service.
/// </summary>
/// <param name="Id">The identifier of the session.</param>
/// <param name="Workspace">
/// The full path of the workspace on the machine of the service, as it was written when the session was opened. Other paths can lead to the
/// same workspace, and only the service knows which ones do.
/// </param>
/// <param name="ActiveRun">The run that works now; <see langword="null"/> when none does.</param>
/// <param name="LastSequence">The number of the last event of the session; 0 before the first.</param>
/// <param name="Runs">The runs of the session, the first one first.</param>
public sealed record SessionInfo(string Id, string Workspace, string? ActiveRun, long LastSequence, IReadOnlyList<RunInfo> Runs);
