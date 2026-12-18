using System.Text.Json;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// The result of one run of a scenario, as it is written next to the run and read for the report.
/// </summary>
internal sealed record RunResult
{
    /// <summary>
    /// The name of the file of a result, in the directory of its run.
    /// </summary>
    public const string FileName = "result.json";

    /// <summary>
    /// The version of the form of a result that this program reads and writes.
    /// </summary>
    public const int CurrentVersion = 1;

    /// <summary>
    /// Gets the version of the form of the result.
    /// </summary>
    public int Version { get; init; } = CurrentVersion;

    /// <summary>
    /// Gets the name of the scenario.
    /// </summary>
    public string Scenario { get; init; } = string.Empty;

    /// <summary>
    /// Gets what the scenario shows.
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name of the run, which is the name of its directory. Where a recording answered, it is the name of the scenario,
    /// with a number when the scenario ran several times. Where a responder or a service answered, it is a number alone.
    /// </summary>
    public string Run { get; init; } = string.Empty;

    /// <summary>
    /// Gets the label that the runs of one evaluation share, such as the name of a validation round.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    /// Gets when the run started.
    /// </summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>
    /// Gets where the answers of the run came from.
    /// </summary>
    public ModelDescription Model { get; init; } = new(ModelDescription.Responder, string.Empty, string.Empty);

    /// <summary>
    /// Gets a value indicating whether every check passed.
    /// </summary>
    public bool Passed { get; init; }

    /// <summary>
    /// Gets how the agent ended the run.
    /// </summary>
    public AgentStatus Status { get; init; }

    /// <summary>
    /// Gets the final answer of the run, or why it stopped.
    /// </summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether a limit stopped the task and the task was continued.
    /// </summary>
    public bool Continued { get; init; }

    /// <summary>
    /// Gets how the agent called its tools, as its settings chose: <c>text</c>, <c>native</c> or <c>auto</c>. A result of a run before the native form
    /// existed has <c>text</c>.
    /// </summary>
    public string ToolCalls { get; init; } = "text";

    /// <summary>
    /// Gets what the checks found, in the order in which they ran.
    /// </summary>
    public IReadOnlyList<CheckOutcome> Checks { get; init; } = [];

    /// <summary>
    /// Gets what the run used.
    /// </summary>
    public RunUsage Usage { get; init; } = new();

    /// <summary>
    /// Gets the calls of every tool, in the order of the first call.
    /// </summary>
    public IReadOnlyList<ToolCount> Tools { get; init; } = [];

    /// <summary>
    /// Reads a result from its file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The result.</returns>
    /// <exception cref="EvaluationException">The file is not a result that this program reads.</exception>
    public static RunResult Load(string path)
    {
        RunResult? result;

        try
        {
            result = JsonSerializer.Deserialize<RunResult>(File.ReadAllText(path), EvaluationJson.Options);
        }
        catch (JsonException exception)
        {
            throw new EvaluationException($"The result '{path}' cannot be read: {exception.Message}", exception);
        }

        return result is { Version: CurrentVersion }
            ? result
            : throw new EvaluationException($"The result '{path}' does not have the version {CurrentVersion} of a result, which this program reads.");
    }

    /// <summary>
    /// Writes the result to a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, EvaluationJson.Options) + "\n");
}
