using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Configuration;

/// <summary>
/// Reads the configuration of the agent. Files are applied in their order, so that a later file replaces single settings of an earlier one,
/// environment variables replace single settings of the files, and what the host sets itself replaces single settings of both.
/// Nothing is read from the workspace: its content is not trusted, and it could otherwise give the agent more rights than the user did.
/// </summary>
public static class AgentConfigurationLoader
{
    /// <summary>
    /// The beginning of the name of an environment variable that sets a setting. The names of the sections and of the setting follow,
    /// separated by two underscores and in any case, such as <c>MTPR_AGENT_LIMITS__MAXCOST</c>.
    /// </summary>
    public const string EnvironmentPrefix = "MTPR_AGENT_";

    private const string sectionSeparator = "__";
    private const string environmentSource = "environment variables";
    private const string hostSource = "settings of the host";

    private static readonly JsonDocumentOptions documentOptions = new() { AllowDuplicateProperties = false };
    private static readonly JsonSerializerOptions indented = new() { WriteIndented = true };

    /// <summary>
    /// Reads the configuration from files and from the environment variables of the process.
    /// </summary>
    /// <param name="files">The configuration files, the most general one first. A file that does not exist is skipped.</param>
    /// <returns>The settings in effect.</returns>
    /// <exception cref="ConfigurationException">A source cannot be read or understood, or a setting has a value that cannot be used.</exception>
    public static AgentConfiguration Load(IEnumerable<string> files) =>
        Load(
            files,
            Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!));

    /// <summary>
    /// Reads the configuration from files and from the given environment variables.
    /// </summary>
    /// <param name="files">The configuration files, the most general one first. A file that does not exist is skipped.</param>
    /// <param name="environment">The environment variables that set single settings and that hold the secrets.</param>
    /// <returns>The settings in effect.</returns>
    /// <exception cref="ConfigurationException">A source cannot be read or understood, or a setting has a value that cannot be used.</exception>
    public static AgentConfiguration Load(IEnumerable<string> files, IReadOnlyDictionary<string, string> environment) => Load(files, environment, own: null);

    /// <summary>
    /// Reads the configuration from files, from the given environment variables, and from settings that the host sets itself.
    /// </summary>
    /// <param name="files">The configuration files, the most general one first. A file that does not exist is skipped.</param>
    /// <param name="environment">The environment variables that set single settings and that hold the secrets.</param>
    /// <param name="own">
    /// Settings in the form of a configuration file that replace the same settings of every file and variable, such as what a user chose
    /// for one session; <see langword="null"/> for none.
    /// </param>
    /// <returns>The settings in effect.</returns>
    /// <exception cref="ConfigurationException">A source cannot be read or understood, or a setting has a value that cannot be used.</exception>
    public static AgentConfiguration Load(IEnumerable<string> files, IReadOnlyDictionary<string, string> environment, JsonObject? own)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(environment);

        var settings = new JsonObject();
        List<string> sources = [];
        List<string> problems = [];

        foreach (var file in files.Select(Path.GetFullPath).Where(File.Exists))
        {
            applyDocument(file, () => File.ReadAllText(file));
        }

        if (apply(settings, environment, problems))
        {
            sources.Add(environmentSource);
        }

        if (own is not null)
        {
            applyDocument(hostSource, () => own.ToJsonString());
        }

        var effective = JsonSerializer.SerializeToElement(settings);

        // Every document was checked by itself, so what does not fit now was set by an environment variable.
        problems.AddRange(new JsonSchemaValidator().Validate(ConfigurationSchema.Root, effective).Errors.Select(error => $"{environmentSource}: {error}"));

        if (problems.Count > 0)
        {
            throw new ConfigurationException(problems);
        }

        return ConfigurationBinder.Bind(effective, environment, sources, settings.ToJsonString(indented));

        void applyDocument(string source, Func<string> content)
        {
            if (read(source, content, problems) is { } document)
            {
                merge(settings, document);
                sources.Add(source);
            }
        }
    }

    /// <returns>The settings of the document, or <see langword="null"/> when a problem was added.</returns>
    private static JsonObject? read(string source, Func<string> content, List<string> problems)
    {
        try
        {
            var text = content();
            var structure = new JsonSchemaValidator().Validate(ConfigurationSchema.Root, JsonElement.Parse(text, documentOptions));

            if (structure.IsValid)
            {
                return JsonNode.Parse(text)!.AsObject();
            }

            problems.AddRange(structure.Errors.Select(error => $"{source}: {error}"));
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            problems.Add($"{source}: The settings cannot be read as JSON: {exception.Message}");
        }

        return null;
    }

    // A section is merged setting by setting. A single value and a list are replaced as a whole.
    private static void merge(JsonObject target, JsonObject source)
    {
        foreach (var (name, value) in source.ToList())
        {
            if (value is JsonObject section && target[name] is JsonObject existing)
            {
                merge(existing, section);
            }
            else
            {
                source.Remove(name);
                target[name] = value;
            }
        }
    }

    /// <returns><see langword="true"/> when a variable set a setting.</returns>
    private static bool apply(JsonObject settings, IReadOnlyDictionary<string, string> environment, List<string> problems)
    {
        var applied = false;

        foreach (var (name, value) in environment.Where(variable => variable.Key.StartsWith(EnvironmentPrefix, StringComparison.OrdinalIgnoreCase)).OrderBy(variable => variable.Key, StringComparer.Ordinal))
        {
            var segments = name[EnvironmentPrefix.Length..].Split(sectionSeparator);

            if (!ConfigurationSchema.TryFindSetting(segments, out var path, out var type))
            {
                problems.Add($"{name}: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.");
            }
            else if (parse(value, type) is not { } node)
            {
                problems.Add($"{name}: The value '{value}' does not fit the setting '{string.Join('.', path)}', which is of the type {type}.");
            }
            else
            {
                set(settings, path, node);
                applied = true;
            }
        }

        return applied;
    }

    private static JsonValue? parse(string value, string type) =>
        type switch
        {
            "string" => JsonValue.Create(value),
            "integer" => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole) ? JsonValue.Create(whole) : null,
            "boolean" => bool.TryParse(value, out var truth) ? JsonValue.Create(truth) : null,
            _ => decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? JsonValue.Create(number) : null
        };

    private static void set(JsonObject settings, List<string> path, JsonNode value)
    {
        var section = settings;

        foreach (var name in path[..^1])
        {
            if (section[name] is not JsonObject next)
            {
                next = [];
                section[name] = next;
            }

            section = next;
        }

        section[path[^1]] = value;
    }
}
