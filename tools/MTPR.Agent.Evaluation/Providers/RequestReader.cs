using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// Reads the requests that a provider of the agent sends to its service, on their way, as the provider simulator reads them when it stands
/// in for the service. The request goes on as it is, and the answer is left alone.
/// </summary>
/// <param name="profile">The provider as the simulator knows it. Its protocol reads the requests.</param>
/// <param name="address">The address of the service, which ends with a slash.</param>
/// <param name="inner">Sends the request.</param>
internal sealed class RequestReader(ProviderProfile profile, Uri address, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    private ProviderCall? last;

    /// <summary>
    /// Takes the last request, which is given out once.
    /// </summary>
    /// <returns>
    /// The request; <see langword="null"/> when none was sent since the last one was taken, or when the simulator would not take it for a request
    /// of the protocol.
    /// </returns>
    public ProviderCall? Take()
    {
        var taken = last;

        last = null;

        return taken;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        last = read(request, await request.Content!.ReadAsStringAsync(cancellationToken));

        return await base.SendAsync(request, cancellationToken);
    }

    // The path behind the address of the service is the path behind the address of the provider in the simulator, whatever the address is.
    // The headers carry the key of the service. The protocol looks for a key in them, and nothing of them is kept.
    private ProviderCall? read(HttpRequestMessage request, string body)
    {
        var uri = request.RequestUri!;
        HeaderDictionary headers = new(request.Headers.ToDictionary(header => header.Key, header => new StringValues([.. header.Value])));

        try
        {
            return profile.Protocol.Read(new(
                profile,
                request.Method.Method,
                $"/{profile.Protocol.Root}{Uri.UnescapeDataString(uri.AbsolutePath[address.AbsolutePath.Length..])}",
                headers,
                new QueryCollection(QueryHelpers.ParseQuery(uri.Query)),
                body));
        }
        catch (ProtocolRejection)
        {
            // The service decides about the request, and its answer is worth recording also without the request.
            return null;
        }
    }
}
