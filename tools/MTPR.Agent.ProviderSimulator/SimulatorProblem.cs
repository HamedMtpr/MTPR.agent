namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// What kind of problem the simulator reports. The value is the HTTP status that the control interface answers with.
/// </summary>
public enum SimulatorProblem
{
    /// <summary>
    /// What was sent cannot be used.
    /// </summary>
    Invalid = 400,

    /// <summary>
    /// The request does not come from a program on the local machine.
    /// </summary>
    Refused = 403,

    /// <summary>
    /// What was asked for does not exist.
    /// </summary>
    NotFound = 404,

    /// <summary>
    /// What was asked for does not fit the state of the simulator.
    /// </summary>
    Conflict = 409,

    /// <summary>
    /// No simulator answers.
    /// </summary>
    Unreachable = 503,
}
