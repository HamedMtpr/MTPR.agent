using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Providers.Anthropic.Mapping;
using MTPR.Agent.Providers.Anthropic.Options;
using MTPR.Agent.Providers.Anthropic.Requests;
using MTPR.Agent.Providers.Anthropic.Responses;

namespace MTPR.Agent.Providers.Anthropic;

/// <summary>
/// Language model backed by the Anthropic Messages API.
/// In the native form of the tool calls, the tools go with the request, the calls of the model come back as <c>tool_use</c> blocks,
/// and the results of the calls of one reply go back together as the <c>tool_result</c> blocks of one user message.
/// </summary>
/// <param name="httpClient">HTTP client whose base address points to the API.</param>
/// <param name="options">Connection settings.</param>
public sealed class AnthropicLanguageModel(HttpClient httpClient,
    AnthropicOptions options) : ILanguageModel
{
    private const string messagesPath = "messages";
    private const string providerName = "Anthropic";
    private const string streamDataPrefix = "data:";
    private const string textDeltaEvent = "content_block_delta";
    private const string blockStartEvent = "content_block_start";
    private const string toolUseBlock = "tool_use";
    private const string toolResultBlock = "tool_result";
    private const string messageDeltaEvent = "message_delta";
    private const string messageStopEvent = "message_stop";
    private const string errorEvent = "error";

    private static readonly JsonElement emptyObject = JsonElement.Parse("{}");

    /// <inheritdoc />
    public async Task<LanguageModelResponse> CompleteAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        MessagesResponse? body;

        using (var httpResponse = await sendAsync(
            toMessagesRequest(request, stream: null),
            HttpCompletionOption.ResponseContentRead,
            cancellationToken))
        {
            body =
                await httpResponse.Content
                    .ReadFromJsonAsync<MessagesResponse>(cancellationToken);
        }

        if (body is null)
        {
            throw new LanguageModelException(
                $"{providerName} response is empty.");
        }

        var text = string.Concat(
            body.Content
                .Where(block => block.Type == "text")
                .Select(block => block.Text));

        return new LanguageModelResponse(
            text,
            StopReasonMapper.Map(body.StopReason),
            toTokenUsage(body.Usage))
        {
            ToolCalls = [.. body.Content
                .Where(block => block.Type == toolUseBlock)
                .Select(block => new NativeToolCall(block.Id ?? string.Empty, block.Name ?? string.Empty, block.Input?.GetRawText() ?? "{}"))],
        };
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var httpResponse = await sendAsync(
            toMessagesRequest(request, stream: true),
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        using StreamReader reader = new (
            await httpResponse.Content.ReadAsStreamAsync(cancellationToken));

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!line.StartsWith(streamDataPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var streamEvent = JsonSerializer.Deserialize<MessagesStreamEvent>(
                line[streamDataPrefix.Length..]);

            switch (streamEvent?.Type)
            {
                case textDeltaEvent when streamEvent.Delta?.Text is { } text:
                    yield return new LanguageModelChunk(text);
                    break;

                case textDeltaEvent when streamEvent.Delta?.PartialJson is { } piece:
                    yield return new LanguageModelChunk(string.Empty) { ToolCalls = [new(streamEvent.Index, null, null, piece)] };
                    break;

                case blockStartEvent when streamEvent.ContentBlock is { Type: toolUseBlock } block:
                    yield return new LanguageModelChunk(string.Empty) { ToolCalls = [new(streamEvent.Index, block.Id, block.Name, string.Empty)] };
                    break;

                case messageDeltaEvent:
                    yield return new LanguageModelChunk(
                        string.Empty,
                        StopReasonMapper.Map(streamEvent.Delta?.StopReason));
                    break;

                case errorEvent:
                    throw new LanguageModelException(
                        $"{providerName} stream reported an error.");

                case messageStopEvent:
                    yield break;
            }
        }
    }

    private async Task<HttpResponseMessage> sendAsync(
        MessagesRequest body,
        HttpCompletionOption completionOption,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage httpRequest = new (HttpMethod.Post, messagesPath);
        httpRequest.Content = JsonContent.Create(body);
        httpRequest.Headers.Add("x-api-key", options.ApiKey);
        httpRequest.Headers.Add("anthropic-version", options.ApiVersion);

        HttpResponseMessage httpResponse;

        try
        {
            httpResponse =
                await httpClient.SendAsync(httpRequest, completionOption, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new LanguageModelException(
                $"{providerName} request could not be sent.",
                exception);
        }

        if (httpResponse.IsSuccessStatusCode)
        {
            return httpResponse;
        }

        using (httpResponse)
        {
            throw await LanguageModelException.FromResponseAsync(providerName, httpResponse, options.ApiKey, cancellationToken);
        }
    }

    private MessagesRequest toMessagesRequest(
        LanguageModelRequest request,
        bool? stream)
    {
        var systemPrompts = request.Messages
            .Where(message => message.Role == ChatRole.System)
            .Select(message => message.Content)
            .ToList();

        return new MessagesRequest
        {
            Model = request.Model,
            System = systemPrompts.Count == 0
                ? null
                : string.Join("\n\n", systemPrompts),
            Messages = toMessages(request.Messages.Where(message => message.Role != ChatRole.System)),
            Tools = request.Tools.Count == 0
                ? null
                : [.. request.Tools.Select(tool => new MessagesTool { Name = tool.Name, Description = tool.Description, InputSchema = tool.ParametersSchema })],
            MaxTokens = request.MaxOutputTokens ?? options.DefaultMaxTokens,
            Temperature = request.Temperature,
            Stream = stream,
        };
    }

    // The results of the calls of one reply follow it as one user message, one tool_result block for each call.
    private static List<MessagesMessage> toMessages(IEnumerable<ChatMessage> messages)
    {
        List<MessagesMessage> mapped = [];

        foreach (var message in messages)
        {
            if (message.Role == ChatRole.Tool)
            {
                var result = new MessagesBlock
                {
                    Type = toolResultBlock,
                    ToolUseId = message.ToolCallId ?? string.Empty,
                    Content = message.Content,
                    IsError = message.IsError ? true : null,
                };

                if (mapped.Count > 0 && mapped[^1].Content is List<MessagesBlock> { Count: > 0 } blocks && blocks[0].Type == toolResultBlock)
                {
                    blocks.Add(result);
                }
                else
                {
                    mapped.Add(new() { Role = "user", Content = new List<MessagesBlock> { result } });
                }

                continue;
            }

            mapped.Add(new()
            {
                Role = message.Role == ChatRole.Assistant ? "assistant" : "user",
                Content = message.ToolCalls.Count == 0 ? message.Content : toBlocks(message),
            });
        }

        return mapped;
    }

    private static List<MessagesBlock> toBlocks(ChatMessage message)
    {
        List<MessagesBlock> blocks = message.Content.Length == 0 ? [] : [new() { Type = "text", Text = message.Content }];

        blocks.AddRange(message.ToolCalls.Select(call => new MessagesBlock
        {
            Type = toolUseBlock,
            Id = call.Id,
            Name = call.Name,
            Input = objectOf(call.Arguments),
        }));

        return blocks;
    }

    // The service reads the arguments of a call as an object. A call whose arguments could not be read goes back without them.
    private static JsonElement objectOf(string arguments)
    {
        try
        {
            var element = JsonElement.Parse(arguments);

            return element.ValueKind == JsonValueKind.Object ? element : emptyObject;
        }
        catch (JsonException)
        {
            return emptyObject;
        }
    }

    private static TokenUsage? toTokenUsage(MessagesUsage? usage)
    {
        if (usage is null)
        {
            return null;
        }

        // The input tokens of the service leave out the tokens of its cache; the agent counts every token that was sent.
        var cached = usage.CacheReadInputTokens;

        return new(usage.InputTokens + usage.CacheCreationInputTokens.GetValueOrDefault() + cached.GetValueOrDefault(), usage.OutputTokens)
        {
            CachedPromptTokens = cached,
        };
    }
}
