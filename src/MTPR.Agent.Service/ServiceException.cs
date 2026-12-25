namespace MTPR.Agent.Service;

/// <summary>
/// The service cannot start: another service works with its data directory, or it cannot use the directory, listen on its port
/// or write its endpoint file.
/// </summary>
public sealed class ServiceException : Exception
{
    /// <summary>
    /// Initializes an exception with what went wrong and its reason.
    /// </summary>
    /// <param name="message">What went wrong, in words for the user.</param>
    /// <param name="innerException">The reason.</param>
    public ServiceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
