using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Protocol;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// The settings of the runs of a service, as configuration files of M12 that every run reads when it starts: the defaults of the service,
/// the files that the service was started with, and the changes of its clients, in this order. The defaults keep the audit logs
/// in the data directory of the service. The changes lie in the data directory as well, and replace single settings of the files before them.
/// </summary>
internal sealed class SettingsStore : ISessionSettings
{
    private static readonly JsonSerializerOptions indented = new() { WriteIndented = true };
    private static readonly JsonDocumentOptions strict = new() { AllowDuplicateProperties = false };

    private readonly Lock gate = new();
    private readonly string defaults;
    private readonly string changes;
    private readonly IReadOnlyList<string> started;
    private readonly Func<IReadOnlyDictionary<string, string>> environment;

    /// <summary>
    /// Initializes the store, and writes the defaults of the service. Changes that clients made before are kept.
    /// </summary>
    /// <param name="files">The configuration files that the service was started with.</param>
    /// <param name="dataDirectory">The data directory of the service.</param>
    /// <param name="environment">Gets the environment variables that the runs read, which hold the keys that clients sent as well.</param>
    public SettingsStore(IReadOnlyList<string> files, string dataDirectory, Func<IReadOnlyDictionary<string, string>> environment)
    {
        started = files;
        this.environment = environment;
        defaults = Path.Combine(dataDirectory, "defaults.json");
        changes = Path.Combine(dataDirectory, "settings.json");

        JsonObject audit = new() { ["audit"] = new JsonObject { ["directory"] = Path.Combine(dataDirectory, "audit") } };

        File.WriteAllText(defaults, audit.ToJsonString());
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Files => [defaults, .. started, changes];

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Environment => environment();

    /// <inheritdoc />
    public AgentConfiguration Read(JsonObject? own)
    {
        // A change puts a new file in the place of the changes. Windows refuses that while somebody reads them, so the reading and the change take turns.
        lock (gate)
        {
            return AgentConfigurationLoader.Load(Files, Environment, own);
        }
    }

    /// <summary>
    /// Describes the settings: the files, the changes and the settings in effect.
    /// </summary>
    /// <returns>The settings.</returns>
    /// <exception cref="ProtocolException">The changes of the clients cannot be read.</exception>
    public SettingsInfo Describe()
    {
        lock (gate)
        {
            var (configuration, problem) = Load();

            return describe(readChanges(), configuration, problem);
        }
    }

    /// <summary>
    /// Describes the settings that the next run of a session works with: those of the service, with what the session has of its own.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <returns>The settings, whose changes are those of the session.</returns>
    public SettingsInfo Describe(Session session)
    {
        try
        {
            return describe(session.OwnSettings, session.ReadConfiguration(), null);
        }
        catch (HostingException exception)
        {
            return describe(session.OwnSettings, null, exception.Message);
        }
    }

    /// <summary>
    /// Reads the settings in effect, as a run reads them when it starts.
    /// </summary>
    /// <returns>The settings, or why they cannot be used.</returns>
    public (AgentConfiguration? Configuration, string? Problem) Load()
    {
        try
        {
            return (Read(own: null), null);
        }
        catch (ConfigurationException exception)
        {
            return (null, exception.Message);
        }
    }

    /// <summary>
    /// Gets the model of the settings in effect.
    /// </summary>
    /// <returns>The model, or <see langword="null"/> when the settings cannot be used.</returns>
    public string? Model() => Load().Configuration?.Agent.Model;

    /// <summary>
    /// Replaces the changes of the clients. Changes that the agent would refuse are not kept.
    /// </summary>
    /// <param name="replacement">The settings that replace single settings of the files, in the form of a configuration file.</param>
    /// <returns>The settings after the change.</returns>
    /// <exception cref="ProtocolException">The agent cannot use the settings with the changes, or the changes cannot be written.</exception>
    public SettingsInfo Change(JsonObject replacement)
    {
        lock (gate)
        {
            var accepted = StoredFile.Replace(changes, replacement.ToJsonString(indented), loadWith);

            // Nothing is read again once the changes are kept. A reading that fails would look like a change that was not made.
            return describe(replacement, accepted, null);
        }
    }

    /// <summary>
    /// Changes single settings among the changes of the clients. What the update does not name stays as it is, also when another client
    /// changed it a moment before. An update after which the agent would refuse the settings is not kept.
    /// </summary>
    /// <param name="update">The settings to change, in the form of a configuration file; <c>null</c> in the place of a value takes a change back.</param>
    /// <returns>The settings after the update.</returns>
    /// <exception cref="ProtocolException">The agent cannot use the settings with the update, or the changes cannot be read or written.</exception>
    public SettingsInfo Update(JsonObject update)
    {
        // No other client changes the settings between the reading of the changes before and the keeping of the new ones.
        lock (gate)
        {
            return Change(ConfigurationPatch.Apply(readChanges(), update));
        }
    }

    /// <returns>The settings with changes that are not kept yet, which are removed when the agent refuses them.</returns>
    private AgentConfiguration loadWith(string proposed)
    {
        try
        {
            return AgentConfigurationLoader.Load([defaults, .. started, proposed], Environment);
        }
        catch (ConfigurationException exception)
        {
            File.Delete(proposed);

            throw new ProtocolException(400, exception.Message);
        }
    }

    private JsonObject readChanges()
    {
        // No client changed anything yet.
        if (!Path.Exists(changes))
        {
            return [];
        }

        try
        {
            return JsonNode.Parse(File.ReadAllText(changes), documentOptions: strict) as JsonObject ?? throw new JsonException("It holds no JSON object.");
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            // An update of changes that somebody damaged would lose what they were, so the user repairs or replaces them himself.
            throw new ProtocolException(400, $"The agent service cannot read '{changes}'. {exception.Message}");
        }
    }

    // Settings that can be used have a problem as well when they limit a cost that nobody can know: they are in effect, and no run starts with them.
    private SettingsInfo describe(JsonObject changed, AgentConfiguration? configuration, string? problem) =>
        configuration is null
            ? new(started, changed, null, problem)
            : new(started, changed, JsonNode.Parse(configuration.Describe())!.AsObject(), configuration.CostLimitProblem);
}
