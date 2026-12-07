namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// Describes the run for which context is requested.
/// </summary>
/// <param name="TaskDescription">The natural-language description of the task.</param>
public sealed record ContextRequest(string TaskDescription);
