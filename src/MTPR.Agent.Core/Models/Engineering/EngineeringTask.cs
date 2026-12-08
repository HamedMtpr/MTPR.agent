using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Models.Engineering;

/// <summary>
/// A task for the engineering agent: what to do, what kind of engineering work it is, and which target verifies it.
/// </summary>
public sealed record EngineeringTask : IAgentTask
{
    /// <summary>
    /// Initializes the task.
    /// </summary>
    /// <param name="description">Natural-language description of the task.</param>
    /// <param name="kind">The kind of engineering work, which selects the workflow and the evidence that completion needs.</param>
    /// <param name="target">The solution or project that is built and tested for the task; empty for the whole workspace.</param>
    /// <param name="id">
    /// The identifier under which the task is stored, so that it can be continued later. A new identifier is created when it is omitted.
    /// </param>
    /// <exception cref="ArgumentException">The description is blank or the identifier is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind is unknown.</exception>
    public EngineeringTask(
        string description,
        EngineeringTaskKind kind = EngineeringTaskKind.General,
        string target = "",
        string? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(target);

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind of the task is unknown.");
        }

        Id = id ?? Guid.NewGuid().ToString("N");

        if (!TaskIdValidator.IsValid(Id))
        {
            throw new ArgumentException($"A task identifier consists of {TaskIdValidator.ExpectedFormat}.", nameof(id));
        }

        Description = description;
        Kind = kind;
        Target = target.Trim();
    }

    /// <summary>
    /// Gets the identifier under which the task is stored.
    /// </summary>
    public string Id { get; }

    /// <inheritdoc />
    public string Description { get; }

    /// <summary>
    /// Gets the kind of engineering work that the task asks for.
    /// </summary>
    public EngineeringTaskKind Kind { get; }

    /// <summary>
    /// Gets the solution or project that is built and tested for the task; empty for the whole workspace.
    /// </summary>
    public string Target { get; }
}
