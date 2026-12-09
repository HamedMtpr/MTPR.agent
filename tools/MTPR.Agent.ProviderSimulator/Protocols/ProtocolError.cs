namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The answer of a call that fails with a status, in the error format of a protocol.
/// </summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body as JSON.</param>
/// <param name="RetryAfterSeconds">The value of the <c>Retry-After</c> header, for a protocol that asks for a wait in that header.</param>
internal sealed record ProtocolError(int Status, string Body, int? RetryAfterSeconds = null);
