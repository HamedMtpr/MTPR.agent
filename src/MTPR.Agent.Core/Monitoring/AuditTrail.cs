using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Writes what one runner does to the audit log. Every entry gets the time and the identifier of the runner,
/// and the secrets that the host knows are removed from its texts first. It remembers an entry that the log did not take: whoever wrote it
/// may answer the failure as one of its own, as the tools do, and a run whose log lacks an entry does not go on.
/// </summary>
internal sealed class AuditTrail(IAuditLog log, SecretRedactor redactor, TimeProvider timeProvider, string run)
{
    private Exception? refused;

    /// <summary>
    /// Gets why the first entry that is missing in the log could not be written; <see langword="null"/> while the log has every entry.
    /// </summary>
    public Exception? Failure => log.Failure ?? refused;

    /// <exception cref="IOException">An entry is missing in the log.</exception>
    public void EnsureComplete()
    {
        if (Failure is { } failure)
        {
            throw new IOException(failure.Message, failure);
        }
    }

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

        try
        {
            log.Write(new(timeProvider.GetUtcNow(), run, kind, data));
        }
        catch (Exception exception)
        {
            refused ??= exception;

            throw;
        }
    }
}
