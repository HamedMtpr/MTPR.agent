using System.Text.Json.Nodes;

namespace MTPR.Agent.Core.Models.Auditing;

/// <summary>
/// One thing that happened while the agent worked, as it is written to the audit log.
/// </summary>
/// <param name="Time">When it happened.</param>
/// <param name="Run">The identifier of the runner that it belongs to.</param>
/// <param name="Kind">What happened, such as <c>tool.called</c> or <c>command.executed</c>.</param>
/// <param name="Data">The details. Secrets that the agent knows are already removed from it.</param>
public sealed record AuditEntry(DateTimeOffset Time, string Run, string Kind, JsonObject Data);
