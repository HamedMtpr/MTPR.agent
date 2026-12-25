namespace MTPR.Agent.Core.Models.Monitoring;

/// <summary>
/// What a run counted up to a moment. Every event of a monitored run carries the counts of its moment, so that nobody who shows
/// a run while it works has to count its events: what he shows is what the report of the run says at its end.
/// </summary>
/// <param name="ModelCalls">The number of model calls that were answered.</param>
/// <param name="ModelRetries">The number of times a failed model call was tried again.</param>
/// <param name="ToolCalls">
/// The number of tool calls that ended, including the calls that were denied. The steps of a composite call count, and the composite call itself does not.
/// </param>
/// <param name="DeniedCalls">
/// The number of tool calls that were denied: by the permissions, by the user, or by a policy that holds whatever the permissions say,
/// such as the one that keeps the agent inside its workspace.
/// </param>
public sealed record RunCounts(int ModelCalls, int ModelRetries, int ToolCalls, int DeniedCalls);
