namespace MTPR.Agent.Core.Exceptions;

/// <summary>
/// Raised when an extension cannot be used. The message is written for the user.
/// </summary>
public sealed class ExtensionException : Exception
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="message">Why the extension cannot be used.</param>
    public ExtensionException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance that wraps another exception.
    /// </summary>
    /// <param name="message">Why the extension cannot be used.</param>
    /// <param name="innerException">The exception that caused the failure.</param>
    public ExtensionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
