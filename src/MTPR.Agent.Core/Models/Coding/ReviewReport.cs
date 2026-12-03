namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Result of a code review performed by the agent.
/// </summary>
/// <param name="Issues">Issues discovered during the review.</param>
/// <param name="Summary">Overall assessment of the changes.</param>
public sealed record ReviewReport(IReadOnlyList<ReviewIssue> Issues, string Summary);
