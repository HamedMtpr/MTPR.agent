namespace MTPR.Agent.Hosting;

/// <summary>
/// What kind of problem keeps the session host from doing what it was asked.
/// </summary>
public enum HostingProblem
{
    /// <summary>
    /// What was asked cannot be done as it was asked: a workspace that does not exist or cannot be opened, settings that cannot be used,
    /// or a task that the session cannot run.
    /// </summary>
    Invalid,

    /// <summary>
    /// What was asked collides with the state of the host: a workspace that is open in another session,
    /// a session that runs a task already, or a session that is closed.
    /// </summary>
    Conflict,
}
