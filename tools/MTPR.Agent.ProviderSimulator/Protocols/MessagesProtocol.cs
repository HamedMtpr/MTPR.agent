using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The Messages protocol of Anthropic. In the native form a request offers tools with their input schema, a message of the model
/// carries its calls as <c>tool_use</c> blocks, and a message of the user carries the results as <c>tool_result</c> blocks.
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

        messages.AddRange(RequestJson.Items(body, "messages").SelectMany(readMessage));
        RequestJson.Number(body, "temperature", 0, 1);

        return new(model, messages, RequestJson.Flag(body, "stream"), maxTokens, RequestJson.Without(body, "model", "messages", "system"))
        {
            Tools = RequestJson.Tools(body),
        };
    }

    /// <inheritdoc />
    public override string Complete(ProviderCall call, Completion completion)
    {
        var body = envelope(call, completion, completion.CompletionTokens);
        var content = new JsonArray();

        // An answer that only calls tools has no text block.
        if (completion.Calls.Count == 0 || completion.Text.Length > 0)
        {
            content.Add(new JsonObject { ["type"] = "text", ["text"] = completion.Text });
        }

        foreach (var toolCall in completion.Calls)
        {
            content.Add(new JsonObject { ["type"] = "tool_use", ["id"] = toolCall.Id, ["name"] = toolCall.Name, ["input"] = NativeCalls.ObjectOf(toolCall.Arguments) });
        }

        body["content"] = content;
        body["stop_reason"] = stopOf(completion);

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
    public override IEnumerable<string> StreamEnd(ProviderCall call, Completion completion)
    {
        yield return Event("content_block_stop", new JsonObject { ["type"] = "content_block_stop", ["index"] = 0 });

        // Every call is a block of its own after the text: its identifier and its name open it, and its arguments follow.
        foreach (var (toolCall, index) in completion.Calls.Select((toolCall, position) => (toolCall, position + 1)))
        {
            yield return Event("content_block_start", new JsonObject
            {
                ["type"] = "content_block_start",
                ["index"] = index,
                ["content_block"] = new JsonObject { ["type"] = "tool_use", ["id"] = toolCall.Id, ["name"] = toolCall.Name, ["input"] = new JsonObject() },
            });
            yield return Event("content_block_delta", new JsonObject
            {
                ["type"] = "content_block_delta",
                ["index"] = index,
                ["delta"] = new JsonObject { ["type"] = "input_json_delta", ["partial_json"] = toolCall.Arguments },
            });
            yield return Event("content_block_stop", new JsonObject { ["type"] = "content_block_stop", ["index"] = index });
        }

        yield return Event("message_delta", new JsonObject
        {
            ["type"] = "message_delta",
            ["delta"] = new JsonObject { ["stop_reason"] = stopOf(completion), ["stop_sequence"] = null },
            ["usage"] = new JsonObject { ["output_tokens"] = completion.CompletionTokens },
        });
        yield return Event("message_stop", new JsonObject { ["type"] = "message_stop" });
    }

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

    private static IEnumerable<ConversationMessage> readMessage(JsonElement message, int index)
    {
        var name = $"messages[{index}]";

        RequestJson.Object(message, $"The field '{name}'");

        var role = RequestJson.Text(message, "role");

        if (role is not (ConversationMessage.User or ConversationMessage.Assistant))
        {
            throw new ProtocolRejection(400, $"The role '{role}' of '{name}' is not one of 'user' and 'assistant'.");
        }

        if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
        {
            return [new(role, RequestJson.Content(message, "content"))];
        }

        List<string> texts = [];
        List<string> calls = [];
        List<ConversationMessage> results = [];

        foreach (var (block, position) in RequestJson.Items(message, "content").Select((block, position) => (block, position)))
        {
            var blockName = $"{name}.content[{position}]";

            RequestJson.Object(block, $"The field '{blockName}'");

            switch (RequestJson.Text(block, "type"))
            {
                case "text":
                    texts.Add(RequestJson.Content(block, "text"));
                    break;

                case "tool_use" when role == ConversationMessage.Assistant:
                    calls.Add(NativeCalls.Block(
                        RequestJson.Text(block, "id"),
                        RequestJson.Text(block, "name"),
                        RequestJson.OptionalSection(block, "input")?.GetRawText() ?? "{}"));
                    break;

                case "tool_result" when role == ConversationMessage.User:
                    results.Add(new(ConversationMessage.Tool, NativeCalls.Result(RequestJson.Text(block, "tool_use_id"), null, resultOf(block))));
                    break;

                case var type:
                    throw new ProtocolRejection(
                        400,
                        $"The block '{blockName}' of the type '{type}' is not text, a tool_use of the assistant or a tool_result of the user. The simulator reads these only.");
            }
        }

        var text = string.Concat(texts);

        if (role == ConversationMessage.Assistant)
        {
            return [new(role, NativeCalls.WithBlocks(text, calls))];
        }

        // The results of the calls come first, as the service reads them, and a text of the user after them.
        return text.Length == 0 ? results : [.. results, new(role, text)];
    }

    // The content of a result is a text, or a list of text blocks.
    private static string resultOf(JsonElement block) =>
        block.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array
            ? string.Concat(content.EnumerateArray().Select(part => RequestJson.Content(RequestJson.Object(part, "A block of a tool_result"), "text")))
            : RequestJson.OptionalContent(block, "content") ?? string.Empty;

    private static string stopOf(Completion completion) =>
        completion.Calls.Count > 0 && completion.Finish == AnswerFinish.Stop ? "tool_use" : nameOf(completion.Finish);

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
