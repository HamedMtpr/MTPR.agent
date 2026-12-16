namespace MTPR.Agent.Hosting;

/// <summary>
/// The session host cannot do what it was asked: a workspace cannot be opened, a run cannot start, or the settings of a run cannot be used.
/// The inner exception, when there is one, is the reason that the agent gave.
/// </summary>
public sealed class HostingException : Exception
{
    /// <summary>
    /// Initializes an exception with what went wrong.
    /// </summary>
    /// <param name="message">What went wrong, in words for the user.</param>
    public HostingException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes an exception with what went wrong and its reason.
    /// </summary>
    /// <param name="message">What went wrong, in words for the user.</param>
    /// <param name="innerException">The reason that the agent gave.</param>
    public HostingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
