using System.Text.Json.Nodes;
using MTPR.Agent.Core.Configuration;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Settings that do not change while a session is open.
/// </summary>
public sealed class SessionSettings : ISessionSettings
{
    /// <summary>
    /// Initializes the settings.
    /// </summary>
    /// <param name="files">The configuration files, the most general one first.</param>
    /// <param name="environment">The environment variables that set single settings and that hold the secrets.</param>
    public SessionSettings(IEnumerable<string> files, IReadOnlyDictionary<string, string> environment)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(environment);

        Files = [.. files];
        Environment = environment;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Files { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Environment { get; }

    /// <inheritdoc />
    public AgentConfiguration Read(JsonObject? own) => AgentConfigurationLoader.Load(Files, Environment, own);
}
