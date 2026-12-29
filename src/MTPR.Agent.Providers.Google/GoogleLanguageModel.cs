using System.Globalization;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Providers.Google.Mapping;
using MTPR.Agent.Providers.Google.Options;
using MTPR.Agent.Providers.Google.Requests;
using MTPR.Agent.Providers.Google.Responses;

namespace MTPR.Agent.Providers.Google;

/// <summary>
/// Language model backed by the Google Gemini API.
/// In the native form of the tool calls, the tools go with the request as function declarations, the calls of the model come back as
/// <c>functionCall</c> parts, and the results of the calls of one reply go back together as the <c>functionResponse</c> parts of one entry.
/// </summary>
/// <param name="httpClient">HTTP client whose base address points to the API.</param>
/// <param name="options">Connection settings.</param>
public sealed class GoogleLanguageModel(HttpClient httpClient,
    GoogleOptions options) : ILanguageModel
{
    private const string providerName = "Google";

    // A wait beyond a day is not a wait that a call sits out, and a number beyond every duration is not a wait at all.
    private const double longestWaitSeconds = 86_400;
    private const string streamDataPrefix = "data:";

    private static readonly JsonElement emptyObject = JsonElement.Parse("{}");

    /// <inheritdoc />
    public async Task<LanguageModelResponse> CompleteAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        GenerateContentResponse? body;

        using (var httpResponse = await sendAsync(
            $"models/{request.Model}:generateContent",
            request,
            HttpCompletionOption.ResponseContentRead,
            cancellationToken))
        {
            body =
                await httpResponse.Content
                    .ReadFromJsonAsync<GenerateContentResponse>(cancellationToken);
        }

        if (body is null)
        {
            throw new LanguageModelException(
                $"{providerName} response is empty.");
        }

        var calls = callsOf(body).ToList();

        return new LanguageModelResponse(
            body.Text,
            finishOf(body.Candidates.FirstOrDefault()?.FinishReason, calls.Count > 0),
            toTokenUsage(body.UsageMetadata))
        {
            ToolCalls = calls,
        };
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var httpResponse = await sendAsync(
            $"models/{request.Model}:streamGenerateContent?alt=sse",
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        using StreamReader reader = new (
            await httpResponse.Content.ReadAsStreamAsync(cancellationToken));

        // Every event carries whole calls, and the calls of the stream are numbered in their order.
        var calls = 0;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!line.StartsWith(streamDataPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var body = JsonSerializer.Deserialize<GenerateContentResponse>(
                line[streamDataPrefix.Length..]);

            if (body is null)
            {
                continue;
            }

            var finishReason = body.Candidates.FirstOrDefault()?.FinishReason;
            List<ToolCallDelta> deltas = [.. callsOf(body).Select(call => new ToolCallDelta(calls++, call.Id, call.Name, call.Arguments) { Signature = call.Signature })];

            // The end of a stream says why the model stopped, so it counts the calls of every earlier event as well as those of the last one.
            yield return new LanguageModelChunk(
                body.Text,
                finishReason is null ? null : finishOf(finishReason, calls > 0))
            {
                ToolCalls = deltas,
            };
        }
    }

    // The service ends an answer that calls functions with STOP, as it ends any other answer; the calls say why the model stopped. Any other end,
    // such as a filter or the token limit, stays what the service says, so that an answer that it withheld is never taken for calls.
    private static FinishReason finishOf(string? reason, bool calls)
    {
        var mapped = FinishReasonMapper.Map(reason);

        return calls && mapped == FinishReason.Stop ? FinishReason.ToolCalls : mapped;
    }

    private async Task<HttpResponseMessage> sendAsync(
        string path,
        LanguageModelRequest request,
        HttpCompletionOption completionOption,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage httpRequest = new (HttpMethod.Post, path);
        httpRequest.Content = JsonContent.Create(toGenerateContentRequest(request));
        httpRequest.Headers.Add("x-goog-api-key", options.ApiKey);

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
            throw await LanguageModelException.FromResponseAsync(providerName, httpResponse, options.ApiKey, cancellationToken, retryDelayOf);
        }
    }

    // The Gemini API names the wait of a busy service in the details of its error, as seconds such as "20s", and sends no header for it.
    private static TimeSpan? retryDelayOf(JsonElement body)
    {
        if (!body.TryGetProperty("error", out var error)
            || error.ValueKind != JsonValueKind.Object
            || !error.TryGetProperty("details", out var details)
            || details.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return details.EnumerateArray()
            .Select(detail => detail.ValueKind == JsonValueKind.Object && detail.TryGetProperty("retryDelay", out var delay) ? secondsOf(delay) : null)
            .FirstOrDefault(wait => wait is not null);
    }

    private static TimeSpan? secondsOf(JsonElement delay)
    {
        if (delay.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = delay.GetString()!;

        return text.EndsWith('s')
            && double.TryParse(text.AsSpan(0, text.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds is >= 0 and <= longestWaitSeconds
                ? TimeSpan.FromSeconds(seconds)
                : null;
    }

    private static GenerateContentRequest toGenerateContentRequest(
        LanguageModelRequest request)
    {
        var systemPrompts = request.Messages
            .Where(message => message.Role == ChatRole.System)
            .Select(message => message.Content)
            .ToList();

        return new GenerateContentRequest
        {
            SystemInstruction = systemPrompts.Count == 0
                ? null
                : toContent(null, string.Join("\n\n", systemPrompts)),
            Contents = toContents(request.Messages.Where(message => message.Role != ChatRole.System)),
            Tools = request.Tools.Count == 0
                ? null
                :
                [
                    new GeminiTool
                    {
                        FunctionDeclarations = [.. request.Tools.Select(tool => new GeminiFunctionDeclaration
                        {
                            Name = tool.Name,
                            Description = tool.Description,
                            ParametersJsonSchema = tool.ParametersSchema,
                        })],
                    },
                ],
            GenerationConfig = new GenerationConfig
            {
                Temperature = request.Temperature,
                MaxOutputTokens = request.MaxOutputTokens,
            },
        };
    }

    // The results of the calls of one reply follow it as one entry, one functionResponse part for each call.
    private static List<GeminiContent> toContents(IEnumerable<ChatMessage> messages)
    {
        List<GeminiContent> contents = [];

        foreach (var message in messages)
        {
            if (message.Role == ChatRole.Tool)
            {
                var response = new GeminiPart
                {
                    FunctionResponse = new()
                    {
                        Id = string.IsNullOrEmpty(message.ToolCallId) ? null : message.ToolCallId,
                        Name = message.ToolName ?? string.Empty,
                        Response = new Dictionary<string, string> { [message.IsError ? "error" : "output"] = message.Content },
                    },
                };

                if (contents.Count > 0 && contents[^1].Parts is [{ FunctionResponse: not null }, ..] parts)
                {
                    parts.Add(response);
                }
                else
                {
                    contents.Add(new() { Role = "user", Parts = [response] });
                }

                continue;
            }

            contents.Add(message.ToolCalls.Count == 0
                ? toContent(message.Role == ChatRole.Assistant ? "model" : "user", message.Content)
                : new() { Role = "model", Parts = toParts(message) });
        }

        return contents;
    }

    private static List<GeminiPart> toParts(ChatMessage message)
    {
        List<GeminiPart> parts = message.Content.Length == 0 ? [] : [new() { Text = message.Content }];

        parts.AddRange(message.ToolCalls.Select(call => new GeminiPart
        {
            FunctionCall = new()
            {
                Id = call.Id.Length == 0 ? null : call.Id,
                Name = call.Name,
                Args = objectOf(call.Arguments),
            },
            ThoughtSignature = call.Signature,
        }));

        return parts;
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

    private static IEnumerable<NativeToolCall> callsOf(GenerateContentResponse body) =>
        (body.Candidates.FirstOrDefault()?.Content?.Parts ?? [])
            .Where(part => part.FunctionCall is not null)
            .Select(part => new NativeToolCall(
                part.FunctionCall!.Id ?? string.Empty,
                part.FunctionCall.Name ?? string.Empty,
                part.FunctionCall.Args?.GetRawText() ?? "{}")
            {
                Signature = part.ThoughtSignature,
            });

    // The tokens of the thoughts are generated, and charged, as the tokens of the answer are, so they count as completion tokens.
    private static TokenUsage? toTokenUsage(GeminiUsage? usage) =>
        usage is null
            ? null
            : new(usage.PromptTokenCount, usage.CandidatesTokenCount + usage.ThoughtsTokenCount.GetValueOrDefault())
            {
                CachedPromptTokens = usage.CachedContentTokenCount,
                ReasoningTokens = usage.ThoughtsTokenCount,
            };

    private static GeminiContent toContent(string? role, string text)
    {
        return new GeminiContent
        {
            Role = role,
            Parts = [new GeminiPart { Text = text }],
        };
    }
}
