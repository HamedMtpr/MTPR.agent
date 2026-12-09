using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The chat completions protocol of OpenAI, which GapGPT, OpenAI-compatible services and local servers speak as well.
/// </summary>
internal sealed class ChatCompletionsProtocol : ProviderProtocol
{
    private const string completionsPath = "/v1/chat/completions";
    private const string bearerPrefix = "Bearer ";

    /// <inheritdoc />
    public override string Root => "v1/";

    /// <inheritdoc />
    public override ProviderCall Read(ProviderRequest request)
    {
        RequirePost(request, request.Path == completionsPath);

        if (request.Profile.KeyRequired && !hasBearerKey(request.Headers.Authorization.ToString()))
        {
            throw new ProtocolRejection(
                401,
                "You didn't provide an API key. You need to provide your API key in an Authorization header using Bearer auth.");
        }

        var body = RequestJson.Body(request.Body);
        var model = RequestJson.Text(body, "model");
        List<ConversationMessage> messages = [.. RequestJson.Items(body, "messages").Select(readMessage)];

        RequestJson.Number(body, "temperature", 0, 2);

        return new(
            model,
            messages,
            RequestJson.Flag(body, "stream"),
            RequestJson.Positive(body, "max_completion_tokens") ?? RequestJson.Positive(body, "max_tokens"),
            RequestJson.Without(body, "model", "messages"),
            UsageInStream: RequestJson.Flag(RequestJson.Section(body, "stream_options"), "include_usage"));
    }

    /// <inheritdoc />
    public override string Complete(ProviderCall call, Completion completion)
    {
        var body = envelope(call, completion, "chat.completion");

        body["choices"] = new JsonArray(new JsonObject
        {
            ["index"] = 0,
            ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = completion.Text, ["refusal"] = null },
            ["logprobs"] = null,
            ["finish_reason"] = nameOf(completion.Finish),
        });
        body["usage"] = usageOf(completion);

        return Json(body);
    }

    /// <inheritdoc />
    public override IEnumerable<string> StreamStart(ProviderCall call, Completion completion) =>
        [chunk(call, completion, new JsonObject { ["role"] = "assistant", ["content"] = string.Empty }, finish: null)];

    /// <inheritdoc />
    public override string StreamPiece(ProviderCall call, Completion completion, string piece) =>
        chunk(call, completion, new JsonObject { ["content"] = piece }, finish: null);

    /// <inheritdoc />
    public override IEnumerable<string> StreamEnd(ProviderCall call, Completion completion)
    {
        yield return chunk(call, completion, new JsonObject(), nameOf(completion.Finish));

        if (call.UsageInStream)
        {
            // The usage comes in a chunk of its own, which has no choice.
            var usage = envelope(call, completion, "chat.completion.chunk");

            usage["choices"] = new JsonArray();
            usage["usage"] = usageOf(completion);

            yield return Event(null, usage);
        }

        yield return "data: [DONE]\n\n";
    }

    /// <inheritdoc />
    public override ProtocolError Error(int status, string message, int? retryAfterSeconds = null)
    {
        var type = status switch
        {
            429 => "requests",
            >= 500 => "server_error",
            _ => "invalid_request_error",
        };

        return new(status, errorBody(message, type, param: null, status == 429 ? "rate_limit_exceeded" : null), retryAfterSeconds);
    }

    /// <inheritdoc />
    public override ProtocolError TooLong(int promptTokens, int limit) =>
        new(400, errorBody(
            $"This model's maximum context length is {limit} tokens. However, your messages resulted in {promptTokens} tokens. Please reduce the length of the messages.",
            "invalid_request_error",
            "messages",
            "context_length_exceeded"));

    private static bool hasBearerKey(string authorization) =>
        authorization.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase)
        && authorization[bearerPrefix.Length..].Trim().Length > 0;

    private static ConversationMessage readMessage(JsonElement message, int index)
    {
        var name = $"messages[{index}]";

        RequestJson.Object(message, $"The field '{name}'");

        var role = RequestJson.Text(message, "role");
        var content = RequestJson.Content(message, "content");

        return role switch
        {
            "system" or "developer" => new(ConversationMessage.System, content),
            "user" or "assistant" => new(role, content),
            _ => throw new ProtocolRejection(
                400,
                $"The role '{role}' of '{name}' is not one of 'system', 'developer', 'user' and 'assistant'. The simulator reads text only."),
        };
    }

    private static string chunk(ProviderCall call, Completion completion, JsonObject delta, string? finish)
    {
        var body = envelope(call, completion, "chat.completion.chunk");

        body["choices"] = new JsonArray(new JsonObject
        {
            ["index"] = 0,
            ["delta"] = delta,
            ["logprobs"] = null,
            ["finish_reason"] = finish,
        });

        return Event(null, body);
    }

    private static JsonObject envelope(ProviderCall call, Completion completion, string kind) =>
        new()
        {
            ["id"] = $"chatcmpl-sim-{completion.ExchangeId}",
            ["object"] = kind,
            ["created"] = completion.Created,
            ["model"] = call.Model,
        };

    private static JsonObject usageOf(Completion completion) =>
        new()
        {
            ["prompt_tokens"] = completion.PromptTokens,
            ["completion_tokens"] = completion.CompletionTokens,
            ["total_tokens"] = completion.PromptTokens + completion.CompletionTokens,
        };

    private static string errorBody(string message, string type, string? param, string? code) =>
        Json(new JsonObject
        {
            ["error"] = new JsonObject { ["message"] = message, ["type"] = type, ["param"] = param, ["code"] = code },
        });

    private static string nameOf(AnswerFinish finish) =>
        finish switch
        {
            AnswerFinish.Length => "length",
            AnswerFinish.Filter => "content_filter",
            _ => "stop",
        };
}
