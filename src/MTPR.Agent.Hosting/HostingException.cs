namespace MTPR.Agent.Hosting;

/// <summary>
/// The session host cannot do what it was asked: a workspace cannot be opened, a run cannot start, or the settings of a run cannot be used.
/// The inner exception, when there is one, is the reason that the agent gave.
/// </summary>
public sealed class HostingException : Exception
{
    /// <summary>
    /// Initializes an exception about something that cannot be done as it was asked.
    /// </summary>
    /// <param name="message">What went wrong, in words for the user.</param>
    public HostingException(string message)
        : this(HostingProblem.Invalid, message)
    {
    }

    /// <summary>
    /// Initializes an exception about something that cannot be done as it was asked, with the reason that the agent gave.
    /// </summary>
    /// <param name="message">What went wrong, in words for the user.</param>
    /// <param name="innerException">The reason that the agent gave.</param>
    public HostingException(string message, Exception innerException)
        : base(message, innerException)
    {
        Problem = HostingProblem.Invalid;
    }

    /// <summary>
    /// Initializes an exception with the kind of its problem.
    /// </summary>
    /// <param name="problem">What kind of problem it is.</param>
    /// <param name="message">What went wrong, in words for the user.</param>
    public HostingException(HostingProblem problem, string message)
        : base(message)
    {
        Problem = problem;
    }

    /// <summary>
    /// Gets what kind of problem it is.
    /// </summary>
    public HostingProblem Problem { get; }
}
