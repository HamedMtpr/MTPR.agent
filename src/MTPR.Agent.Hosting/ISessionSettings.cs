namespace MTPR.Agent.Hosting;

/// <summary>
/// The settings that a run of a session reads when it starts: the configuration files and the environment variables of the agent.
/// A setting that changes between two runs takes effect with the next run.
/// </summary>
public interface ISessionSettings
{
    /// <summary>
    /// Gets the configuration files, the most general one first. A later file replaces single settings of an earlier one.
    /// </summary>
    IReadOnlyList<string> Files { get; }

    /// <summary>
    /// Gets the environment variables that set single settings and that hold the secrets, such as the key of the audit log.
    /// </summary>
    IReadOnlyDictionary<string, string> Environment { get; }
}
