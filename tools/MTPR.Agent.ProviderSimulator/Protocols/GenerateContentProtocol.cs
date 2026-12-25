using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The generate-content protocol of the Google Gemini API. In the native form a request offers function declarations as tools,
/// an entry of the model carries its calls as <c>functionCall</c> parts, and an entry of the user carries the results as
/// <c>functionResponse</c> parts.
/// </summary>
internal sealed class GenerateContentProtocol : ProviderProtocol
{
    private const string modelsPath = "/v1beta/models/";
    private const string completeMethod = "generateContent";
    private const string streamMethod = "streamGenerateContent";

    /// <inheritdoc />
    public override string Root => "v1beta/";

    /// <inheritdoc />
    public override ProviderCall Read(ProviderRequest request)
    {
        var (model, method) = targetOf(request.Path);

        RequirePost(request, model.Length > 0 && method is completeMethod or streamMethod);

        if (string.IsNullOrWhiteSpace(request.Headers["x-goog-api-key"]) && string.IsNullOrWhiteSpace(request.Query["key"]))
        {
            throw new ProtocolRejection(
                403,
                "Method doesn't allow unregistered callers (callers without established identity). Please use API Key or other form of API consumer identity to call this API.");
        }

        var body = RequestJson.Body(request.Body);
        List<ConversationMessage> messages = [];

        // The instructions are a field of their own in this protocol, under one of two names. They become the first message of the conversation.
        if ((RequestJson.OptionalSection(body, "systemInstruction") ?? RequestJson.OptionalSection(body, "system_instruction")) is { } instructions)
        {
            messages.Add(new(ConversationMessage.System, textOf(instructions)));
        }

        messages.AddRange(RequestJson.Items(body, "contents").SelectMany(readContent));

        var configuration = RequestJson.Section(body, "generationConfig");

        RequestJson.Number(configuration, "temperature", 0, 2);

        return new(
            model,
            messages,
            method == streamMethod,
            RequestJson.Positive(configuration, "maxOutputTokens"),
            RequestJson.Without(body, "contents", "systemInstruction", "system_instruction"),
            StreamedAsEvents: request.Query["alt"] == "sse")
        {
            Tools = RequestJson.Tools(body),
        };
    }

    /// <inheritdoc />
    public override string Complete(ProviderCall call, Completion completion) =>
        Json(response(call, completion, completion.Text, completion.Calls, last: true));

    /// <inheritdoc />
    public override IEnumerable<string> StreamStart(ProviderCall call, Completion completion) =>
        call.StreamedAsEvents ? [] : ["["];

    /// <inheritdoc />
    public override string StreamPiece(ProviderCall call, Completion completion, string piece) =>
        frame(call, response(call, completion, piece, [], last: false), ",\n");

    /// <inheritdoc />
    /// <remarks>The calls of the answer come whole with its last part, as the service streams them.</remarks>
    public override IEnumerable<string> StreamEnd(ProviderCall call, Completion completion) =>
        [frame(call, response(call, completion, string.Empty, completion.Calls, last: true), "]")];

    /// <inheritdoc />
    public override ProtocolError Error(int status, string message, int? retryAfterSeconds = null)
    {
        var name = status switch
        {
            400 => "INVALID_ARGUMENT",
            403 => "PERMISSION_DENIED",
            404 => "NOT_FOUND",
            429 => "RESOURCE_EXHAUSTED",
            500 => "INTERNAL",
            503 => "UNAVAILABLE",
            504 => "DEADLINE_EXCEEDED",
            _ => "UNKNOWN",
        };
        JsonObject error = new() { ["code"] = status, ["message"] = message, ["status"] = name };

        // This API asks for a wait in the body of the error, not in a header.
        if (retryAfterSeconds is { } seconds)
        {
            error["details"] = new JsonArray(new JsonObject
            {
                ["@type"] = "type.googleapis.com/google.rpc.RetryInfo",
                ["retryDelay"] = $"{seconds}s",
            });
        }

        return new(status, Json(new JsonObject { ["error"] = error }));
    }

    /// <inheritdoc />
    public override ProtocolError TooLong(int promptTokens, int limit) =>
        Error(400, $"The input token count ({promptTokens}) exceeds the maximum number of tokens allowed ({limit}).");

    // The path names the model and the operation: /v1beta/models/{model}:{operation}.
    private static (string Model, string Method) targetOf(string path)
    {
        var target = path.StartsWith(modelsPath, StringComparison.Ordinal) ? path[modelsPath.Length..] : string.Empty;
        var colon = target.LastIndexOf(':');

        return colon < 0 ? (string.Empty, string.Empty) : (target[..colon], target[(colon + 1)..]);
    }

    private static IEnumerable<ConversationMessage> readContent(JsonElement content, int index)
    {
        var name = $"contents[{index}]";

        RequestJson.Object(content, $"The field '{name}'");

        var role = (RequestJson.OptionalContent(content, "role") ?? ConversationMessage.User) switch
        {
            ConversationMessage.User => ConversationMessage.User,
            "model" => ConversationMessage.Assistant,
            var other => throw new ProtocolRejection(400, $"The role '{other}' of '{name}' is not one of 'user' and 'model'."),
        };
        List<string> texts = [];
        List<string> calls = [];
        List<ConversationMessage> results = [];

        foreach (var (part, position) in RequestJson.Items(content, "parts").Select((part, position) => (part, position)))
        {
            var partName = $"{name}.parts[{position}]";

            RequestJson.Object(part, $"The field '{partName}'");

            if (role == ConversationMessage.Assistant && RequestJson.OptionalSection(part, "functionCall") is { } functionCall)
            {
                calls.Add(NativeCalls.Block(
                    RequestJson.OptionalContent(functionCall, "id"),
                    RequestJson.Text(functionCall, "name"),
                    RequestJson.OptionalSection(functionCall, "args")?.GetRawText() ?? "{}"));
            }
            else if (role == ConversationMessage.User && RequestJson.OptionalSection(part, "functionResponse") is { } functionResponse)
            {
                results.Add(new(
                    ConversationMessage.Tool,
                    NativeCalls.Result(RequestJson.OptionalContent(functionResponse, "id"), RequestJson.Text(functionResponse, "name"), responseOf(functionResponse))));
            }
            else
            {
                texts.Add(RequestJson.Content(part, "text"));
            }
        }

        var text = string.Concat(texts);

        if (role == ConversationMessage.Assistant)
        {
            return [new(role, NativeCalls.WithBlocks(text, calls))];
        }

        // The results of the calls come first, as the service reads them, and a text of the user after them.
        return text.Length == 0 && results.Count > 0 ? results : [.. results, new(role, text)];
    }

    // The response of a call is an object. The agent puts what the call returned under "output", or under "error" for a call that failed.
    private static string responseOf(JsonElement functionResponse)
    {
        var response = RequestJson.OptionalSection(functionResponse, "response") ?? throw new ProtocolRejection(400, "A functionResponse needs a response object.");

        return RequestJson.OptionalContent(response, "output") ?? RequestJson.OptionalContent(response, "error") ?? response.GetRawText();
    }

    private static string textOf(JsonElement content) =>
        string.Concat(RequestJson.Items(content, "parts").Select(part => RequestJson.Content(RequestJson.Object(part, "A part"), "text")));

    private static string frame(ProviderCall call, JsonObject data, string separator) =>
        call.StreamedAsEvents ? Event(null, data) : Json(data) + separator;

    private static JsonObject response(ProviderCall call, Completion completion, string text, IReadOnlyList<CompletionCall> calls, bool last)
    {
        var parts = new JsonArray();

        // A part that only calls functions has no text.
        if (calls.Count == 0 || text.Length > 0)
        {
            parts.Add(new JsonObject { ["text"] = text });
        }

        foreach (var toolCall in calls)
        {
            parts.Add(new JsonObject
            {
                ["functionCall"] = new JsonObject { ["id"] = toolCall.Id, ["name"] = toolCall.Name, ["args"] = NativeCalls.ObjectOf(toolCall.Arguments) },
            });
        }

        JsonObject candidate = new()
        {
            ["content"] = new JsonObject { ["parts"] = parts, ["role"] = "model" },
        };
        JsonObject body = new() { ["candidates"] = new JsonArray(candidate) };

        // The reason of the end and the usage come with the last part of an answer.
        if (last)
        {
            candidate["finishReason"] = nameOf(completion.Finish);
            body["usageMetadata"] = new JsonObject
            {
                ["promptTokenCount"] = completion.PromptTokens,
                ["candidatesTokenCount"] = completion.CompletionTokens,
                ["totalTokenCount"] = completion.PromptTokens + completion.CompletionTokens,
            };
        }

        candidate["index"] = 0;
        body["modelVersion"] = call.Model;
        body["responseId"] = $"sim-{completion.ExchangeId}";

        return body;
    }

    private static string nameOf(AnswerFinish finish) =>
        finish switch
        {
            AnswerFinish.Length => "MAX_TOKENS",
            AnswerFinish.Filter => "SAFETY",
            _ => "STOP",
        };
}
