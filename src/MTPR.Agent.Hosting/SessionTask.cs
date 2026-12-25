using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Workflows;

namespace MTPR.Agent.Hosting;

/// <summary>
/// The work of a run: a coding task, an engineering task, the continuation of an engineering task, a workflow, or a message of a conversation.
/// </summary>
public sealed record SessionTask
{
    private SessionTask(SessionTaskKind kind, string text, EngineeringTaskKind engineeringKind, string target, string identifier)
    {
        Kind = kind;
        Text = text;
        EngineeringKind = engineeringKind;
        Target = target;
        Identifier = identifier;
    }

    /// <summary>
    /// Gets what the run works on.
    /// </summary>
    public SessionTaskKind Kind { get; }

    /// <summary>
    /// Gets the task as the user wrote it. A continuation works on the task of its checkpoint, and its text is empty.
    /// The text of a workflow is its input, such as the name of a module.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the kind of an engineering task, and <see cref="EngineeringTaskKind.General"/> for the other tasks.
    /// </summary>
    public EngineeringTaskKind EngineeringKind { get; }

    /// <summary>
    /// Gets the project or solution with which an engineering task is verified; empty when the agent finds it.
    /// </summary>
    public string Target { get; }

    /// <summary>
    /// Gets the identifier of an engineering task, given or created, and the identifier of the task that a continuation continues.
    /// A coding task and a message have none, and their identifier is empty. The identifier of a workflow is its name.
    /// </summary>
    public string Identifier { get; }

    /// <summary>
    /// Gets whether a message starts a new conversation, whose runs know nothing of the messages before it.
    /// The first message of a session starts one in any case.
    /// </summary>
    public bool StartsConversation { get; private init; }

    /// <summary>
    /// Creates a coding task.
    /// </summary>
    /// <param name="text">The task as the user wrote it.</param>
    /// <returns>The task.</returns>
    public static SessionTask Coding(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        return new(SessionTaskKind.Coding, text, EngineeringTaskKind.General, string.Empty, string.Empty);
    }

    /// <summary>
    /// Creates a message of the conversation of the session.
    /// </summary>
    /// <param name="text">The message as the user wrote it.</param>
    /// <param name="startsConversation">Whether the message starts a new conversation instead of going on with the last one.</param>
    /// <returns>The task.</returns>
    public static SessionTask Message(string text, bool startsConversation = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        return new(SessionTaskKind.Message, text, EngineeringTaskKind.General, string.Empty, string.Empty) { StartsConversation = startsConversation };
    }

    /// <summary>
    /// Creates an engineering task.
    /// </summary>
    /// <param name="text">The task as the user wrote it.</param>
    /// <param name="kind">The kind of the task, which chooses its workflow.</param>
    /// <param name="target">The project or solution with which the task is verified; empty when the agent finds it.</param>
    /// <param name="identifier">The identifier of the task; a new one when omitted.</param>
    /// <returns>The task.</returns>
    /// <exception cref="ArgumentException">The text is empty, or the identifier has a form that a task identifier cannot have.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not known.</exception>
    public static SessionTask Engineering(string text, EngineeringTaskKind kind = EngineeringTaskKind.General, string target = "", string? identifier = null)
    {
        // The agent checks a task when it is created, so a task that the agent would refuse is refused before a run starts.
        EngineeringTask task = new(text, kind, target, identifier);

        return new(SessionTaskKind.Engineering, task.Description, task.Kind, task.Target, task.Id);
    }

    /// <summary>
    /// Creates the continuation of an engineering task.
    /// </summary>
    /// <param name="identifier">The identifier of the task.</param>
    /// <returns>The task.</returns>
    public static SessionTask Continue(string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);

        return new(SessionTaskKind.Continuation, string.Empty, EngineeringTaskKind.General, string.Empty, identifier);
    }

    /// <summary>
    /// Creates the run of a workflow, which calls no model.
    /// </summary>
    /// <param name="name">The name of the workflow, one of <see cref="WorkflowNames.All"/>.</param>
    /// <param name="input">The input of the workflow, such as the name of a module.</param>
    /// <returns>The task.</returns>
    /// <exception cref="ArgumentException">No workflow has the name, or the input is empty.</exception>
    public static SessionTask Workflow(string name, string input)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input);

        if (!WorkflowNames.All.Contains(name, StringComparer.Ordinal))
        {
            throw new ArgumentException($"No workflow is named '{name}'. The workflows are: {string.Join(", ", WorkflowNames.All)}.", nameof(name));
        }

        return new(SessionTaskKind.Workflow, input, EngineeringTaskKind.General, string.Empty, name);
    }

    /// <summary>
    /// Gets the engineering task of the agent.
    /// </summary>
    internal EngineeringTask ToEngineeringTask() => new(Text, EngineeringKind, Target, Identifier);
}
