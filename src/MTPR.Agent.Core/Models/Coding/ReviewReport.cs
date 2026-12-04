namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Result of a code review performed by the agent.
/// </summary>
/// <param name="Issues">Issues discovered during the review.</param>
/// <param name="Summary">Overall assessment of the changes.</param>
/// <param name="IncompleteReasons">Reasons why the review cannot establish completion.</param>
/// <param name="ChangeInput">Change content collected independently of review findings.</param>
public sealed record ReviewReport(
    IReadOnlyList<ReviewIssue> Issues,
    string Summary,
    IReadOnlyList<string>? IncompleteReasons = null,
    ReviewChangeInput? ChangeInput = null);
