using System.Text.Json;
using System.Text.Json.Serialization;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.Evaluation.Scenarios;

/// <summary>
/// A task for the agent, the repository that the agent works in, and the checks that decide whether the task was done.
/// The checks look at what the run left behind and never take the word of the model for it.
/// </summary>
internal sealed record Scenario
{
    /// <summary>
    /// The name of the file that describes a scenario, in the directory of the scenario.
    /// </summary>
    public const string FileName = "scenario.json";

    /// <summary>
    /// Gets the name of the scenario, which is the name of its directory.
    /// </summary>
    [JsonIgnore]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the full path of the directory of the scenario.
    /// </summary>
    [JsonIgnore]
    public string Directory { get; init; } = string.Empty;

    /// <summary>
    /// Gets what the scenario shows, in one line.
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Gets the task as the agent is given it. Its JSON form is a string or the list of its lines.
    /// </summary>
    [JsonConverter(typeof(TextLinesConverter))]
    public string Task { get; init; } = string.Empty;

    /// <summary>
    /// Gets the kind of engineering work. With a kind the task runs as an engineering task with its workflow and its checkpoint;
    /// without one it runs as a coding task, or as the first message of a conversation when messages follow it.
    /// </summary>
    public EngineeringTaskKind? Kind { get; init; }

    /// <summary>
    /// Gets the messages that the user sends after the task, each when the answer to the message before it has arrived.
    /// With them the scenario is a conversation, whose first message is the task.
    /// </summary>
    public IReadOnlyList<string> FollowUps { get; init; } = [];

    /// <summary>
    /// Gets the solution or the project that is built and tested for the task; empty for the whole workspace.
    /// </summary>
    public string Target { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the agent gets the knowledge of the workspace: its indexes, its memory and their tools.
    /// </summary>
    public bool Knowledge { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether the user of the scenario approves what the permissions leave to the user.
    /// </summary>
    public bool Approve { get; init; } = true;

    /// <summary>
    /// Gets the settings of the agent for this scenario, in the form of a configuration file. They replace single settings
    /// of the settings that all scenarios share.
    /// </summary>
    public JsonElement? Settings { get; init; }

    /// <summary>
    /// Gets the settings that a host adds when it continues the task after a limit stopped it. Without them the task is not continued.
    /// </summary>
    public JsonElement? Continuation { get; init; }

    /// <summary>
    /// Gets the checks of the outcome, in the order in which they run.
    /// </summary>
    public IReadOnlyList<ScenarioCheck> Checks { get; init; } = [];

    /// <summary>
    /// Gets the workflow that does the routine of the task without a model, for a comparison with the agent;
    /// <see langword="null"/> for a scenario that only the agent does.
    /// </summary>
    public ScenarioWorkflow? Workflow { get; init; }

    /// <summary>
    /// Gets a value indicating whether the scenario is a conversation: the user sends more messages than the task.
    /// </summary>
    [JsonIgnore]
    public bool IsConversation => FollowUps.Count > 0;

    /// <summary>
    /// Gets what the user says in the order in which it is said: the task, and the messages that follow it in a conversation.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> Messages => [Task, .. FollowUps];

    /// <summary>
    /// Gets the directory with the repository that the agent works in. Every run works in a copy of it.
    /// </summary>
    [JsonIgnore]
    public string WorkspaceDirectory => Path.Combine(Directory, "workspace");

    /// <summary>
    /// Gets the directory with documentation that lies outside the workspace: the agent reaches it only through its knowledge tools.
    /// A scenario does not need to have one.
    /// </summary>
    [JsonIgnore]
    public string KnowledgeDirectory => Path.Combine(Directory, "knowledge");
}
