using Microsoft.AspNetCore.Http;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The request of a provider as it arrived, for the protocol that checks it.
/// </summary>
/// <param name="Profile">The provider that the request was sent to.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path after the name of the provider, for example <c>/v1/chat/completions</c>.</param>
/// <param name="Headers">The headers.</param>
/// <param name="Query">The query of the address.</param>
/// <param name="Body">The body as text.</param>
internal sealed record ProviderRequest(
    ProviderProfile Profile,
    string Method,
    string Path,
    IHeaderDictionary Headers,
    IQueryCollection Query,
    string Body);
