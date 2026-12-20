using System.Net;

namespace MTPR.Agent.Client;

/// <summary>
/// The service refused a request, or it cannot be reached.
/// </summary>
public sealed class AgentServiceException : Exception
{
    /// <summary>
    /// Initializes an exception with what the service answered.
    /// </summary>
    /// <param name="status">The status of the answer.</param>
    /// <param name="message">What the service said is wrong.</param>
    public AgentServiceException(HttpStatusCode status, string message)
        : base(message)
    {
        Status = status;
    }

    /// <summary>
    /// Initializes an exception about a service that did not start.
    /// </summary>
    /// <param name="message">What went wrong.</param>
    public AgentServiceException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes an exception about a service that cannot be reached.
    /// </summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The reason.</param>
    public AgentServiceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Gets the status of the answer; <see langword="null"/> when the service could not be reached.
    /// </summary>
    public HttpStatusCode? Status { get; }
}
