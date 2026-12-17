namespace MTPR.Agent.Service.CommandLine;

/// <summary>
/// The options of the service cannot be understood.
/// </summary>
/// <param name="message">What is wrong with them.</param>
internal sealed class UsageException(string message) : Exception(message);
