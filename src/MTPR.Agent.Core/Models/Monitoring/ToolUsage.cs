namespace MTPR.Agent.Core.Models.Monitoring;

/// <summary>
/// How often one tool was called during a run, and how long its calls took.
/// </summary>
/// <param name="Tool">The name of the tool.</param>
/// <param name="Calls">The number of calls.</param>
/// <param name="Failures">The number of calls that did not succeed, including the calls that were denied.</param>
/// <param name="Duration">The time that all calls took together.</param>
/// <param name="Longest">The time that the longest call took.</param>
public sealed record ToolUsage(string Tool, int Calls, int Failures, TimeSpan Duration, TimeSpan Longest);
