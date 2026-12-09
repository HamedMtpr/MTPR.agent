namespace MTPR.Agent.Core.Exceptions;

/// <summary>
/// Raised when a run used up one of its resource limits. The message is written for the user.
/// </summary>
/// <param name="limit">The name of the limit that was used up.</param>
/// <param name="message">Which limit was used up, and what the run used.</param>
public sealed class ResourceLimitException(string limit, string message) : Exception(message)
{
    /// <summary>
    /// Gets the name of the limit that was used up.
    /// </summary>
    public string Limit { get; } = limit;
}
