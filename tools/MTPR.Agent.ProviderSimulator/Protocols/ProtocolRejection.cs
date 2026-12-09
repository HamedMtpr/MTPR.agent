namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// Raised by a protocol for a request that the service would reject: for its path, for the way its key is sent, or for the form of its body.
/// </summary>
internal sealed class ProtocolRejection : Exception
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="status">The HTTP status that the service answers with.</param>
    /// <param name="message">What is wrong with the request.</param>
    public ProtocolRejection(int status, string message)
        : base(message)
    {
        Status = status;
    }

    /// <summary>
    /// Gets the HTTP status that the service answers with.
    /// </summary>
    public int Status { get; }
}
