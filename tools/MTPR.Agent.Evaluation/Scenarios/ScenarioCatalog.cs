using System.Text.Json;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Evaluation.Scenarios;

/// <summary>
/// The scenarios of a directory. Every directory below it is one scenario, and a file next to them holds the settings that all scenarios share.
/// </summary>
internal sealed class ScenarioCatalog
{
    /// <summary>
    /// The name of the configuration file that all scenarios share, in the directory of the scenarios.
    /// </summary>
    public const string SettingsFileName = "settings.json";

    private static readonly string defaultLocation = Path.Combine("evaluation", "scenarios");

    private ScenarioCatalog(string directory, IReadOnlyList<Scenario> scenarios)
    {
        var settings = Path.Combine(directory, SettingsFileName);

        Directory = directory;
        Scenarios = scenarios;
        SettingsFile = File.Exists(settings) ? settings : null;
    }

    /// <summary>
    /// Gets the full path of the directory of the scenarios.
    /// </summary>
    public string Directory { get; }

    /// <summary>
    /// Gets the scenarios, ordered by their names.
    /// </summary>
    public IReadOnlyList<Scenario> Scenarios { get; }

    /// <summary>
    /// Gets the configuration file that all scenarios share; <see langword="null"/> when the directory has none.
    /// </summary>
    public string? SettingsFile { get; }

    /// <summary>
    /// Finds the directory of the scenarios.
    /// </summary>
    /// <param name="named">The directory that the caller names; <see langword="null"/> to look for the scenarios of the repository.</param>
    /// <param name="currentDirectory">The directory that the search starts in: it and the directories above it are searched for <c>evaluation/scenarios</c>.</param>
    /// <returns>The full path of the directory.</returns>
    /// <exception cref="EvaluationException">The directory does not exist, or none was found.</exception>
    public static string Locate(string? named, string currentDirectory)
    {
        if (named is not null)
        {
            var directory = Path.GetFullPath(named, currentDirectory);

            return System.IO.Directory.Exists(directory)
                ? directory
                : throw new EvaluationException($"The directory of the scenarios '{directory}' does not exist.");
        }

        for (DirectoryInfo? directory = new(currentDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, defaultLocation);

            if (System.IO.Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new EvaluationException(
            $"No directory '{defaultLocation}' was found in '{currentDirectory}' or above it. Start the command inside the repository, or name the directory with the option --scenarios.");
    }

    /// <summary>
    /// Reads the scenarios of a directory.
    /// </summary>
    /// <param name="directory">The directory of the scenarios.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="EvaluationException">A scenario cannot be read or cannot run. The message names every problem.</exception>
    public static ScenarioCatalog Load(string directory)
    {
        List<Scenario> scenarios = [];
        List<string> problems = [];

        foreach (var scenarioDirectory in System.IO.Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(scenarioDirectory);

            try
            {
                var scenario = read(scenarioDirectory) with { Name = name, Directory = scenarioDirectory };

                problems.AddRange(problemsOf(scenario).Select(problem => $"The scenario '{name}' {problem}"));
                scenarios.Add(scenario);
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException or IOException)
            {
                problems.Add($"The scenario '{name}' cannot be read: {exception.Message}");
            }
        }

        return problems.Count == 0
            ? new(directory, scenarios)
            : throw new EvaluationException(string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// Finds a scenario by its name.
    /// </summary>
    /// <exception cref="EvaluationException">No scenario has the name.</exception>
    public Scenario Find(string name) =>
        Scenarios.FirstOrDefault(scenario => scenario.Name == name)
        ?? throw new EvaluationException($"The scenario '{name}' is not known. The scenarios are {Texts.Quote(Scenarios.Select(scenario => scenario.Name))}.");

    private static Scenario read(string directory) =>
        JsonSerializer.Deserialize<Scenario>(File.ReadAllText(Path.Combine(directory, Scenario.FileName)), EvaluationJson.Options)
        ?? throw new JsonException("The file is empty.");

    private static IEnumerable<string> problemsOf(Scenario scenario)
    {
        // The name of a scenario names its directory and, where a recording answers, its run. It is as plain as the identifier of a task.
        if (!TaskIdValidator.IsValid(scenario.Name))
        {
            yield return $"has a name that cannot be used: a name consists of {TaskIdValidator.ExpectedFormat}.";
        }

        if (string.IsNullOrWhiteSpace(scenario.Title))
        {
            yield return "has no title.";
        }

        if (string.IsNullOrWhiteSpace(scenario.Task))
        {
            yield return "has no task.";
        }

        if (scenario.FollowUps.Any(string.IsNullOrWhiteSpace))
        {
            yield return "has a follow-up without a text.";
        }

        if (scenario.IsConversation && (scenario.Kind is not null || scenario.Workflow is not null))
        {
            yield return "has follow-ups beside a kind or a workflow: a conversation is neither an engineering task nor the routine of a workflow.";
        }

        if (!System.IO.Directory.Exists(scenario.WorkspaceDirectory))
        {
            yield return "has no directory 'workspace' with the repository that the agent works in.";
        }

        if (!isObjectOrMissing(scenario.Settings) || !isObjectOrMissing(scenario.Continuation))
        {
            yield return "has settings that are not a JSON object.";
        }

        if (scenario.Continuation is not null && scenario.Kind is null)
        {
            yield return "names a continuation without a kind: only an engineering task is continued after a limit.";
        }

        if (scenario.Checks.Count == 0)
        {
            yield return "has no check. A scenario needs a check that does not rely on what the model says.";
        }

        foreach (var check in scenario.Checks)
        {
            if (check.Problem(scenario) is { } problem)
            {
                yield return $"has a check '{check.DisplayName}' that {problem}";
            }
        }

        foreach (var problem in scenario.Workflow?.Problems() ?? [])
        {
            yield return problem;
        }
    }

    private static bool isObjectOrMissing(JsonElement? settings) => settings is null || settings.Value.ValueKind == JsonValueKind.Object;
}
