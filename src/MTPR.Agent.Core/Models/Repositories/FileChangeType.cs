namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents the type of change applied to a file.
/// </summary>
public enum FileChangeType
{
    /// <summary>
    /// File was added.
    /// </summary>
    Added,

    /// <summary>
    /// File was modified.
    /// </summary>
    Modified,

    /// <summary>
    /// File was deleted.
    /// </summary>
    Deleted,

    /// <summary>
    /// File was renamed or moved.
    /// </summary>
    Renamed,

    /// <summary>
    /// File was copied.
    /// </summary>
    Copied
}
