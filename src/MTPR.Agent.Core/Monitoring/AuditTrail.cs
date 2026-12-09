using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Writes what one runner does to the audit log. Every entry gets the time and the identifier of the runner,
/// and the secrets that the host knows are removed from its texts first.
/// </summary>
internal sealed class AuditTrail(IAuditLog log, SecretRedactor redactor, TimeProvider timeProvider, string run)
{
    /// <param name="kind">What happened.</param>
    /// <param name="data">The details: texts, numbers and truth values by name.</param>
    public void Write(string kind, JsonObject data)
    {
        foreach (var name in data.Select(property => property.Key).ToList())
        {
            if (data[name] is JsonValue value && value.TryGetValue<string>(out var text))
            {
                data[name] = redactor.Redact(text);
            }
        }

        log.Write(new(timeProvider.GetUtcNow(), run, kind, data));
    }
}
