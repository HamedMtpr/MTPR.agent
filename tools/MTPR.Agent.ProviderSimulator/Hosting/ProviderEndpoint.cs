using Microsoft.AspNetCore.Http;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Answers the request of a provider: the protocol of the provider checks it, the desk finds its answer, and the writer sends the answer.
/// </summary>
/// <param name="desk">Finds the answer of a request.</param>
/// <param name="writer">Sends an answer.</param>
/// <param name="output">Receives a line for every request that a protocol rejects.</param>
/// <param name="stopping">Cancelled when the simulator stops.</param>
internal sealed class ProviderEndpoint(ExchangeDesk desk, AnswerWriter writer, TextWriter output, CancellationToken stopping)
{
    /// <summary>
    /// Answers one request.
    /// </summary>
    /// <param name="context">The request and its response.</param>
    /// <param name="profile">The provider that the request was sent to.</param>
    /// <param name="path">The path after the name of the provider.</param>
    public async Task HandleAsync(HttpContext context, ProviderProfile profile, string path)
    {
        using var left = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);
        var protocol = profile.Protocol;

        try
        {
            using StreamReader reader = new(context.Request.Body);
            var call = protocol.Read(new(
                profile,
                context.Request.Method,
                path,
                context.Request.Headers,
                context.Request.Query,
                await reader.ReadToEndAsync(left.Token)));

            await writer.WriteAsync(context, protocol, call, await desk.ReceiveAsync(profile, call, left.Token), left.Token);
        }
        catch (ProtocolRejection rejection)
        {
            // A request that the service would reject is no exchange. The key that it may carry is not written anywhere.
            output.WriteLine($"Rejected a request to '{profile.Name}' with the status {rejection.Status}: {rejection.Message}");
            await AnswerWriter.WriteErrorAsync(context, protocol.Error(rejection.Status, rejection.Message), left.Token);
        }
        catch (OperationCanceledException)
        {
            // The caller gave up while its answer was on the way, or the simulator stops: nobody reads what would be written.
            context.Abort();
        }
    }
}
