using Microsoft.AspNetCore.Http;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Sends a request where it belongs: to the provider that its path names, or to the control interface.
/// </summary>
internal sealed class RequestRouter(ProviderEndpoint providers, ControlEndpoint control)
{
    /// <summary>
    /// The beginning of the paths of the control interface.
    /// </summary>
    public const string ControlPath = "/simulator/";

    /// <summary>
    /// Answers one request.
    /// </summary>
    public Task HandleAsync(HttpContext context)
    {
        var path = context.Request.Path.Value!;

        if (RequestGuard.Refusal(context) is { } refusal)
        {
            return ControlEndpoint.WriteProblemAsync(context, SimulatorProblem.Refused, refusal);
        }

        if (path.StartsWith(ControlPath, StringComparison.Ordinal))
        {
            return control.HandleAsync(context, path[ControlPath.Length..]);
        }

        // The first part of the path names the provider, as the host name does for the real service.
        return ProviderProfile.All.FirstOrDefault(profile => path.StartsWith($"/{profile.Name}/", StringComparison.Ordinal)) is { } profile
            ? providers.HandleAsync(context, profile, path[(profile.Name.Length + 1)..])
            : ControlEndpoint.WriteProblemAsync(
                context,
                SimulatorProblem.NotFound,
                $"The path '{path}' names no provider. The providers are '{string.Join("', '", ProviderProfile.All.Select(profile => profile.Name))}', and the control interface is at '{ControlPath}'.");
    }
}
