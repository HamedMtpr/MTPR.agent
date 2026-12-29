using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Providers.OpenAiProtocol.Mapping;
using MTPR.Agent.Providers.OpenAiProtocol.Requests;
using MTPR.Agent.Providers.OpenAiProtocol.Responses;

namespace MTPR.Agent.Providers.OpenAiProtocol;

/// <summary>
/// Base class for language models that speak the OpenAI chat completions protocol.
/// Derived classes supply the provider name and the authorization scheme.
/// In the native form of the tool calls, the tools go as functions with the request, the calls of the model come back as
/// <c>tool_calls</c>, and every result goes back as a message of the role <c>tool</c>.
/// </summary>
/// <param name="httpClient">HTTP client whose base address points to the API.</param>
public abstract class ChatCompletionsLanguageModel(HttpClient httpClient)
    : ILanguageModel
{
    private const string chatCompletionsPath = "chat/completions";
    private const string streamDataPrefix = "data:";
    private const string streamDoneMarker = "[DONE]";

    /// <summary>
    /// Gets the provider name used in error messages.
    /// </summary>
    protected abstract string ProviderName { get; }

    /// <inheritdoc />
    public async Task<LanguageModelResponse> CompleteAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        ChatCompletionResponse? body;

        using (var httpResponse = await sendAsync(
            toChatCompletionRequest(request, stream: null),
            HttpCompletionOption.ResponseContentRead,
            cancellationToken))
        {
            body =
                await httpResponse.Content
                    .ReadFromJsonAsync<ChatCompletionResponse>(cancellationToken);
        }

        var choice = body?.Choices.FirstOrDefault();

        if (body is null || choice is null)
        {
            throw new LanguageModelException(
                $"{ProviderName} response contains no choices.");
        }

        return new LanguageModelResponse(
            choice.Message?.Content ?? string.Empty,
            FinishReasonMapper.Map(choice.FinishReason),
            toTokenUsage(body.Usage))
        {
            ToolCalls = [.. (choice.Message?.ToolCalls ?? []).Select(call => new NativeToolCall(
                call.Id ?? string.Empty,
                call.Function?.Name ?? string.Empty,
                call.Function?.Arguments ?? string.Empty))],
        };
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var httpResponse = await sendAsync(
            toChatCompletionRequest(request, stream: true),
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

            var data = line[streamDataPrefix.Length..].Trim();

            if (data == streamDoneMarker)
            {
                yield break;
            }

            var chunk = JsonSerializer.Deserialize<ChatCompletionStreamChunk>(data);
            var choice = chunk?.Choices.FirstOrDefault();

            if (choice is null)
            {
                continue;
            }

            yield return new LanguageModelChunk(
                choice.Delta?.Content ?? string.Empty,
                choice.FinishReason is null
                    ? null
                    : FinishReasonMapper.Map(choice.FinishReason))
            {
                ToolCalls = [.. (choice.Delta?.ToolCalls ?? []).Select(part => new ToolCallDelta(
                    part.Index,
                    part.Id,
                    part.Function?.Name,
                    part.Function?.Arguments ?? string.Empty))],
            };
        }
    }

    /// <summary>
    /// Adds the authorization information required by the provider to the request. The key in the <c>Authorization</c> header is kept out of
    /// what the service says about a failure.
    /// </summary>
    /// <param name="request">The outgoing HTTP request.</param>
    protected abstract void ApplyAuthorization(HttpRequestMessage request);

    private async Task<HttpResponseMessage> sendAsync(
        ChatCompletionRequest body,
        HttpCompletionOption completionOption,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage httpRequest = new (HttpMethod.Post,
            chatCompletionsPath);
        httpRequest.Content = JsonContent.Create(body);
        ApplyAuthorization(httpRequest);

        HttpResponseMessage httpResponse;

        try
        {
            httpResponse =
                await httpClient.SendAsync(httpRequest, completionOption, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new LanguageModelException(
                $"{ProviderName} request could not be sent.",
                exception);
        }

        if (httpResponse.IsSuccessStatusCode)
        {
            return httpResponse;
        }

        using (httpResponse)
        {
            throw await LanguageModelException.FromResponseAsync(ProviderName, httpResponse, httpRequest.Headers.Authorization?.Parameter, cancellationToken);
        }
    }

    private static ChatCompletionRequest toChatCompletionRequest(
        LanguageModelRequest request,
        bool? stream)
    {
        return new ChatCompletionRequest
        {
            Model = request.Model,
            Messages = request.Messages
                .Select(toMessage)
                .ToList(),
            Tools = request.Tools.Count == 0
                ? null
                : [.. request.Tools.Select(tool => new ChatCompletionTool
                {
                    Function = new()
                    {
                        Name = tool.Name,
                        Description = tool.Description,
                        Parameters = tool.ParametersSchema,
                    },
                })],
            Temperature = request.Temperature,
            MaxTokens = request.MaxOutputTokens,
            Stream = stream,
        };
    }

    private static ChatCompletionMessage toMessage(ChatMessage message)
    {
        // A message of the model that only calls tools has no text, and the protocol says so with null.
        var calls = message.ToolCalls.Count == 0
            ? null
            : message.ToolCalls
                .Select(call => new ChatCompletionToolCall
                {
                    Id = call.Id,
                    Function = new() { Name = call.Name, Arguments = call.Arguments },
                })
                .ToList();

        return new ChatCompletionMessage
        {
            Role = RoleMapper.Map(message.Role),
            Content = calls is not null && message.Content.Length == 0 ? null : message.Content,
            ToolCalls = calls,
            ToolCallId = message.Role == ChatRole.Tool ? message.ToolCallId ?? string.Empty : null,
        };
    }

    private static TokenUsage? toTokenUsage(ChatCompletionUsage? usage)
    {
        return usage is null
            ? null
            : new TokenUsage(usage.PromptTokens, usage.CompletionTokens)
            {
                CachedPromptTokens = usage.PromptTokensDetails?.CachedTokens,
                ReasoningTokens = usage.CompletionTokensDetails?.ReasoningTokens,
            };
    }
}
