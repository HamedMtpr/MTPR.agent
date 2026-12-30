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
public sealed record SessionInfo(string Id, string Workspace, string? ActiveRun, long LastSequence, IReadOnlyList<RunInfo> Runs)
{
    /// <summary>
    /// Determines whether a request for approval took no answer any more when the service described the session: somebody answered it, it
    /// expired, or its run stopped. The events of a session tell everything since it was opened, so a client that comes later finds such requests
    /// among them, and has nothing to ask its user about them.
    /// </summary>
    /// <param name="requested">The event of the request, which has the type <see cref="ServiceEventTypes.ApprovalRequested"/>.</param>
    /// <returns>
    /// <see langword="true"/> when the request was decided by then; <see langword="false"/> when it waited, or when the run asked later.
    /// </returns>
    public bool WasDecided(ServiceEvent requested)
    {
        ArgumentNullException.ThrowIfNull(requested);

        // The service reads the number of the last event before it reads the runs, so every request up to that number is among those that wait, or
        // it is decided.
        return requested.Sequence <= LastSequence && !Runs.Any(run => run.PendingApprovals.Any(waiting => waiting.Id == requested.Approval!.Id));
    }
}
