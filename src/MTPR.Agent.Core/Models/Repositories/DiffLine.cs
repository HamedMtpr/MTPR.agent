namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents a single line in a diff hunk.
/// </summary>
/// <param name="Type">The type of line (context, addition, deletion).</param>
/// <param name="Content">The actual content of the line.</param>
public sealed record DiffLine(DiffLineType Type, string Content);
