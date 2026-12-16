using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// How often a run called one tool.
/// </summary>
/// <param name="Tool">The name of the tool.</param>
/// <param name="Calls">The number of calls.</param>
/// <param name="Failed">The number of calls that ran and did not succeed.</param>
/// <param name="Refused">The number of calls that were not let through.</param>
internal sealed record ToolCount(string Tool, int Calls, int Failed, int Refused)
{
    /// <returns>The counts of every tool, in the order of the first call.</returns>
    public static IReadOnlyList<ToolCount> Of(IReadOnlyList<ToolCallRecord> calls) =>
    [
        .. calls.GroupBy(call => call.Tool).Select(tool => new ToolCount(
            tool.Key,
            tool.Count(),
            tool.Count(call => call.Status == ToolCallRecord.Failed),
            tool.Count(call => call.Status == ToolCallRecord.Refused))),
    ];
}
