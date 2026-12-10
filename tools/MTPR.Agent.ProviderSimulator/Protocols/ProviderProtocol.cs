using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// One of the protocols that the providers of the agent speak. A protocol checks a request as the service does,
/// and writes an answer, a stream and an error in the format of the service.
/// </summary>
internal abstract class ProviderProtocol
{
    private static readonly JsonSerializerOptions wire = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Gets the part of the path that the base address of a provider ends with, for example <c>v1/</c>.
    /// </summary>
    public abstract string Root { get; }

    /// <summary>
    /// Checks a request and reduces it to what every protocol has in common.
    /// </summary>
    /// <param name="request">The request as it arrived.</param>
    /// <returns>The call.</returns>
    /// <exception cref="ProtocolRejection">The service would reject the request.</exception>
    public abstract ProviderCall Read(ProviderRequest request);

    /// <returns>The body of the answer to a call that is not streamed.</returns>
    public abstract string Complete(ProviderCall call, Completion completion);

    /// <returns>What a stream sends before the text.</returns>
    public abstract IEnumerable<string> StreamStart(ProviderCall call, Completion completion);

    /// <returns>What a stream sends for one chunk of the text.</returns>
    public abstract string StreamPiece(ProviderCall call, Completion completion, string piece);

    /// <returns>What a stream sends after the text.</returns>
    public abstract IEnumerable<string> StreamEnd(ProviderCall call, Completion completion);

    /// <returns>The answer of a call that fails with a status.</returns>
    public abstract ProtocolError Error(int status, string message, int? retryAfterSeconds = null);

    /// <returns>The refusal of a request that is too long for the model.</returns>
    public abstract ProtocolError TooLong(int promptTokens, int limit);

    /// <summary>
    /// Rejects a request that does not address the operation of the protocol.
    /// </summary>
    protected static void RequirePost(ProviderRequest request, bool pathIsKnown)
    {
        if (!pathIsKnown)
        {
            throw new ProtocolRejection(404, $"The path '{request.Path}' is not a path of this API.");
        }

        if (request.Method != "POST")
        {
            throw new ProtocolRejection(405, $"The method {request.Method} is not allowed on the path '{request.Path}'.");
        }
    }

    /// <returns>The JSON text of a value, with the characters of every language written as they are.</returns>
    protected static string Json(JsonNode value) => value.ToJsonString(wire);

    /// <returns>One server-sent event.</returns>
    protected static string Event(string? name, JsonNode data) =>
        (name is null ? string.Empty : $"event: {name}\n") + $"data: {Json(data)}\n\n";
}
