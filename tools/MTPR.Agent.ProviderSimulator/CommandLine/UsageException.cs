namespace MTPR.Agent.ProviderSimulator.CommandLine;

/// <summary>
/// Raised for a command line that cannot be understood.
/// </summary>
internal sealed class UsageException : Exception
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="message">What is wrong with the command line.</param>
    public UsageException(string message)
        : base(message)
    {
    }
}
