namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents the type of a diff line.
/// </summary>
public enum DiffLineType
{
    /// <summary>
    /// Context line (unchanged).
    /// </summary>
    Context,

    /// <summary>
    /// Line was added.
    /// </summary>
    Addition,

    /// <summary>
    /// Line was deleted.
    /// </summary>
    Deletion
}
