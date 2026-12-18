using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The chat completions protocol of OpenAI, which GapGPT, OpenAI-compatible services and local servers speak as well.
/// In the native form a request offers functions as tools, a message of the model carries its calls as <c>tool_calls</c>,
/// and a message of the role <c>tool</c> carries the result of a call.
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
            UsageInStream: RequestJson.Flag(RequestJson.Section(body, "stream_options"), "include_usage"))
        {
            Tools = RequestJson.Tools(body),
        };
    }

    /// <inheritdoc />
    public override string Complete(ProviderCall call, Completion completion)
    {
        var body = envelope(call, completion, "chat.completion");

        JsonObject message = new()
        {
            ["role"] = "assistant",

            // A message that only calls tools has no text, and the service says so with null.
            ["content"] = completion.Calls.Count > 0 && completion.Text.Length == 0 ? null : completion.Text,
            ["refusal"] = null,
        };

        if (completion.Calls.Count > 0)
        {
            message["tool_calls"] = new JsonArray([.. completion.Calls.Select(call => (JsonNode)new JsonObject
            {
                ["id"] = call.Id,
                ["type"] = "function",
                ["function"] = new JsonObject { ["name"] = call.Name, ["arguments"] = call.Arguments },
            })]);
        }

        body["choices"] = new JsonArray(new JsonObject
        {
            ["index"] = 0,
            ["message"] = message,
            ["logprobs"] = null,
            ["finish_reason"] = finishOf(completion),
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
        // A call comes in two chunks: its identifier and its name first, then its arguments, as the service streams them.
        foreach (var (toolCall, index) in completion.Calls.Select((toolCall, index) => (toolCall, index)))
        {
            yield return chunk(call, completion, callDelta(new JsonObject
            {
                ["index"] = index,
                ["id"] = toolCall.Id,
                ["type"] = "function",
                ["function"] = new JsonObject { ["name"] = toolCall.Name, ["arguments"] = string.Empty },
            }), finish: null);
            yield return chunk(call, completion, callDelta(new JsonObject
            {
                ["index"] = index,
                ["function"] = new JsonObject { ["arguments"] = toolCall.Arguments },
            }), finish: null);
        }

        yield return chunk(call, completion, new JsonObject(), finishOf(completion));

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

        // A message of the model that calls tools needs no text.
        if (role == "assistant" && RequestJson.OptionalList(message, "tool_calls") is { } calls)
        {
            return new(
                ConversationMessage.Assistant,
                NativeCalls.WithBlocks(RequestJson.OptionalContent(message, "content") ?? string.Empty, [.. calls.Select((call, position) => blockOf(call, $"{name}.tool_calls[{position}]"))]));
        }

        var content = RequestJson.Content(message, "content");

        return role switch
        {
            "system" or "developer" => new(ConversationMessage.System, content),
            "user" or "assistant" => new(role, content),
            "tool" => new(ConversationMessage.Tool, NativeCalls.Result(RequestJson.Text(message, "tool_call_id"), null, content)),
            _ => throw new ProtocolRejection(
                400,
                $"The role '{role}' of '{name}' is not one of 'system', 'developer', 'user', 'assistant' and 'tool'. The simulator reads text only."),
        };
    }

    private static string blockOf(JsonElement call, string name)
    {
        RequestJson.Object(call, $"The field '{name}'");

        var function = RequestJson.Object(RequestJson.OptionalSection(call, "function") ?? throw new ProtocolRejection(400, $"The field '{name}.function' is required."), $"The field '{name}.function'");

        return NativeCalls.Block(RequestJson.Text(call, "id"), RequestJson.Text(function, "name"), RequestJson.Content(function, "arguments"));
    }

    private static JsonObject callDelta(JsonObject call) => new() { ["tool_calls"] = new JsonArray(call) };

    private static string finishOf(Completion completion) =>
        completion.Calls.Count > 0 && completion.Finish == AnswerFinish.Stop ? "tool_calls" : nameOf(completion.Finish);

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
