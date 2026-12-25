using System.Text.Json.Nodes;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Exceptions;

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

    /// <summary>
    /// Reads the settings in effect. Whoever can change the files while a session is open lets nobody read them during a change.
    /// </summary>
    /// <param name="own">The settings that a session has of its own, which replace the same settings of the files and the variables; <see langword="null"/> for none.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="ConfigurationException">The settings cannot be used.</exception>
    AgentConfiguration Read(JsonObject? own);
}
