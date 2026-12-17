namespace MTPR.Agent.Service.Protocol;

/// <summary>
/// A request of a client cannot be answered as it was asked. The service answers it with the status and the message.
/// </summary>
/// <param name="status">The status of the answer, such as 400 or 404.</param>
/// <param name="message">What is wrong, in words for the user.</param>
internal sealed class ProtocolException(int status, string message) : Exception(message)
{
    /// <summary>
    /// Gets the status of the answer.
    /// </summary>
    public int Status { get; } = status;
}
