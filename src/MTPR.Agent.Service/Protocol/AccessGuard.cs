using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace MTPR.Agent.Service.Protocol;

/// <summary>
/// Lets a request pass only when it comes from a program on the local machine that holds the secret of the service. The service changes
/// files and starts commands, so it is a way into the machine. A page in a browser can send requests to the local machine as well:
/// it names its site in the Origin header, or it reaches the service under a host name of its own, and either is refused.
/// </summary>
internal static class AccessGuard
{
    private const string scheme = "Bearer ";

    private static readonly string[] localHosts = ["127.0.0.1", "localhost"];

    /// <summary>
    /// Says why a request is refused.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="secret">The secret of the service.</param>
    /// <returns>The status and the reason of the refusal, or <see langword="null"/> for a request that may pass.</returns>
    public static (int Status, string Reason)? Refusal(HttpContext context, string secret)
    {
        var request = context.Request;

        if (context.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote))
        {
            return (403, "The agent service answers the local machine only.");
        }

        if (!localHosts.Contains(request.Host.Host, StringComparer.OrdinalIgnoreCase))
        {
            return (403, "The agent service is addressed as 127.0.0.1 or as localhost.");
        }

        // The pages that the service itself may serve one day name the service as their origin. Every other site is refused.
        if (request.Headers.Origin.Count > 0 && !string.Equals(request.Headers.Origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            return (403, "The agent service does not answer the pages of other sites.");
        }

        return holdsSecret(request.Headers.Authorization.ToString(), secret)
            ? null
            : (401, "The request needs the secret of the agent service.");
    }

    // The comparison takes as long for a wrong secret as for the right one, so that the secret cannot be guessed from the time of the answers.
    private static bool holdsSecret(string authorization, string secret) =>
        authorization.StartsWith(scheme, StringComparison.Ordinal)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(authorization[scheme.Length..]), Encoding.UTF8.GetBytes(secret));
}
