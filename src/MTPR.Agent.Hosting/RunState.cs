namespace MTPR.Agent.Hosting;

/// <summary>
/// Whether a run still works.
/// </summary>
public enum RunState
{
    /// <summary>
    /// The run works on its task.
    /// </summary>
    Running,

    /// <summary>
    /// The run ended, and its result is known.
    /// </summary>
    Ended,
}
