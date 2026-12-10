using System.Net;
using Microsoft.AspNetCore.Http;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Refuses every request that does not come from a program on the local machine. The simulator has no keys and no accounts,
/// so nothing else stands between it and whoever reaches its port.
/// </summary>
internal static class RequestGuard
{
    private static readonly string[] localHosts = ["127.0.0.1", "localhost"];

    /// <returns>Why the request is refused, or <see langword="null"/> for a request of a program on the local machine.</returns>
    public static string? Refusal(HttpContext context)
    {
        if (context.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote))
        {
            return "The provider simulator answers the local machine only.";
        }

        // A page in a browser can send requests to the local machine. It names itself in the Origin header,
        // or it reaches the simulator under a host name of its own.
        if (context.Request.Headers.ContainsKey("Origin"))
        {
            return "The provider simulator does not answer the pages of a browser.";
        }

        return localHosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase)
            ? null
            : "The provider simulator is addressed as 127.0.0.1 or as localhost.";
    }
}
