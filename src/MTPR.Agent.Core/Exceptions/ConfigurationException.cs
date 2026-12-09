namespace MTPR.Agent.Core.Exceptions;

/// <summary>
/// Raised when the configuration of the agent cannot be used. The message is written for the user and names every problem.
/// </summary>
/// <param name="problems">What is wrong, each with the source and the setting that it is about.</param>
public sealed class ConfigurationException(IReadOnlyList<string> problems)
    : Exception($"The configuration of the agent is not valid. {string.Join(" ", problems)}")
{
    /// <summary>
    /// Gets what is wrong, each with the source and the setting that it is about.
    /// </summary>
    public IReadOnlyList<string> Problems { get; } = problems;
}
