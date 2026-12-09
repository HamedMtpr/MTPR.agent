using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The Messages protocol of Anthropic.
/// </summary>
internal sealed class MessagesProtocol : ProviderProtocol
{
    private const string messagesPath = "/v1/messages";

    /// <inheritdoc />
    public override string Root => "v1/";

    /// <inheritdoc />
    public override ProviderCall Read(ProviderRequest request)
    {
        RequirePost(request, request.Path == messagesPath);

        if (string.IsNullOrWhiteSpace(request.Headers["x-api-key"]))
        {
            throw new ProtocolRejection(401, "x-api-key header is required");
        }

        if (string.IsNullOrWhiteSpace(request.Headers["anthropic-version"]))
        {
            throw new ProtocolRejection(400, "anthropic-version: header is required");
        }

        var body = RequestJson.Body(request.Body);
        var model = RequestJson.Text(body, "model");
        var maxTokens = RequestJson.Positive(body, "max_tokens") ?? throw new ProtocolRejection(400, "max_tokens: Field required");
        List<ConversationMessage> messages = [];

        // The instructions are a field of their own in this protocol. They become the first message of the conversation.
        if (RequestJson.OptionalContent(body, "system") is { } instructions)
        {
            messages.Add(new(ConversationMessage.System, instructions));
        }

        messages.AddRange(RequestJson.Items(body, "messages").Select(readMessage));
        RequestJson.Number(body, "temperature", 0, 1);

        return new(model, messages, RequestJson.Flag(body, "stream"), maxTokens, RequestJson.Without(body, "model", "messages", "system"));
    }

    /// <inheritdoc />
    public override string Complete(ProviderCall call, Completion completion)
    {
        var body = envelope(call, completion, completion.CompletionTokens);

        body["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = completion.Text });
        body["stop_reason"] = nameOf(completion.Finish);

        return Json(body);
    }

    /// <inheritdoc />
    public override IEnumerable<string> StreamStart(ProviderCall call, Completion completion) =>
    [
        Event("message_start", new JsonObject { ["type"] = "message_start", ["message"] = envelope(call, completion, outputTokens: 0) }),
        Event("content_block_start", new JsonObject
        {
            ["type"] = "content_block_start",
            ["index"] = 0,
            ["content_block"] = new JsonObject { ["type"] = "text", ["text"] = string.Empty },
        }),
        Event("ping", new JsonObject { ["type"] = "ping" }),
    ];

    /// <inheritdoc />
    public override string StreamPiece(ProviderCall call, Completion completion, string piece) =>
        Event("content_block_delta", new JsonObject
        {
            ["type"] = "content_block_delta",
            ["index"] = 0,
            ["delta"] = new JsonObject { ["type"] = "text_delta", ["text"] = piece },
        });

    /// <inheritdoc />
    public override IEnumerable<string> StreamEnd(ProviderCall call, Completion completion) =>
    [
        Event("content_block_stop", new JsonObject { ["type"] = "content_block_stop", ["index"] = 0 }),
        Event("message_delta", new JsonObject
        {
            ["type"] = "message_delta",
            ["delta"] = new JsonObject { ["stop_reason"] = nameOf(completion.Finish), ["stop_sequence"] = null },
            ["usage"] = new JsonObject { ["output_tokens"] = completion.CompletionTokens },
        }),
        Event("message_stop", new JsonObject { ["type"] = "message_stop" }),
    ];

    /// <inheritdoc />
    public override ProtocolError Error(int status, string message, int? retryAfterSeconds = null)
    {
        var type = status switch
        {
            401 => "authentication_error",
            403 => "permission_error",
            404 => "not_found_error",
            413 => "request_too_large",
            429 => "rate_limit_error",
            529 => "overloaded_error",
            >= 500 => "api_error",
            _ => "invalid_request_error",
        };

        return new(
            status,
            Json(new JsonObject
            {
                ["type"] = "error",
                ["error"] = new JsonObject { ["type"] = type, ["message"] = message },
                ["request_id"] = "req_sim",
            }),
            retryAfterSeconds);
    }

    /// <inheritdoc />
    public override ProtocolError TooLong(int promptTokens, int limit) =>
        Error(400, $"prompt is too long: {promptTokens} tokens > {limit} maximum");

    private static ConversationMessage readMessage(JsonElement message, int index)
    {
        var name = $"messages[{index}]";

        RequestJson.Object(message, $"The field '{name}'");

        var role = RequestJson.Text(message, "role");
        var content = RequestJson.Content(message, "content");

        return role is ConversationMessage.User or ConversationMessage.Assistant
            ? new(role, content)
            : throw new ProtocolRejection(400, $"The role '{role}' of '{name}' is not one of 'user' and 'assistant'.");
    }

    private static JsonObject envelope(ProviderCall call, Completion completion, int outputTokens) =>
        new()
        {
            ["id"] = $"msg_sim_{completion.ExchangeId}",
            ["type"] = "message",
            ["role"] = "assistant",
            ["model"] = call.Model,
            ["content"] = new JsonArray(),
            ["stop_reason"] = null,
            ["stop_sequence"] = null,
            ["usage"] = new JsonObject { ["input_tokens"] = completion.PromptTokens, ["output_tokens"] = outputTokens },
        };

    private static string nameOf(AnswerFinish finish) =>
        finish switch
        {
            AnswerFinish.Length => "max_tokens",
            AnswerFinish.Filter => "refusal",
            _ => "end_turn",
        };
}
