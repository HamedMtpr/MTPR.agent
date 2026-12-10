namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// How a simulated call fails.
/// </summary>
public enum FailureKind
{
    /// <summary>
    /// The provider answers with an HTTP status that reports a failure, in the error format of the protocol.
    /// </summary>
    Status,

    /// <summary>
    /// The provider answers with a body that cannot be read as its format.
    /// </summary>
    Unreadable,

    /// <summary>
    /// The connection breaks: before the answer of a complete call, or in the middle of a stream.
    /// </summary>
    Disconnect,

    /// <summary>
    /// The provider refuses the request because it is too long for the model.
    /// </summary>
    TooLong,
}
