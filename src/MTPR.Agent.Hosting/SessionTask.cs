using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Hosting;

/// <summary>
/// The work of a run: a coding task, an engineering task, or the continuation of an engineering task.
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
    /// A coding task has none, and its identifier is empty.
    /// </summary>
    public string Identifier { get; }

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
    /// Gets the engineering task of the agent.
    /// </summary>
    internal EngineeringTask ToEngineeringTask() => new(Text, EngineeringKind, Target, Identifier);
}
