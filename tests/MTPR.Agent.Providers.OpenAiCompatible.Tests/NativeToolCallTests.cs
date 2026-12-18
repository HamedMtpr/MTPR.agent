using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Providers.OpenAiCompatible.Options;
using MTPR.Agent.Providers.OpenAiCompatible.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Providers.OpenAiCompatible.Tests;

/// <summary>
/// The native form of the tool calls in the chat completions protocol, which the OpenAI-compatible provider shares with OpenAI and GapGPT.
/// </summary>
public sealed class NativeToolCallTests : UnitTest
{
    private static readonly ToolDefinition readFile = new(
        "read_file",
        "Reads a file.",
        JsonElement.Parse("""{"type":"object","properties":{"path":{"type":"string"}},"required":["path"],"additionalProperties":false}"""));

    [Fact]
    public async Task CompleteAsync_Should_SendTheTools_TheCallsAndTheirResults()
    {
        var handler = createHandler("""{ "choices": [ { "message": { "content": "Done." }, "finish_reason": "stop" } ] }""");
        var request = new LanguageModelRequest(
            "deepseek-v4.1-flash",
            [
                new(ChatRole.User, "Read the readme."),
                new(ChatRole.Assistant, string.Empty) { ToolCalls = [new("call_1", "read_file", """{"path":"README.md"}""")] },
                new(ChatRole.Tool, "Succeeded\n# Sample") { ToolCallId = "call_1", ToolName = "read_file" },
                new(ChatRole.Assistant, "Reading another one.") { ToolCalls = [new("call_2", "read_file", """{"path":"a.md"}""")] },
                new(ChatRole.Tool, "Failed\nNo such file.") { ToolName = "read_file", IsError = true },
            ])
        {
            Tools = [readFile],
        };

        await createModel(handler).CompleteAsync(request, CancellationToken.None);

        var body = JsonElement.Parse(handler.RequestBody!);
        var messages = body.GetProperty("messages");

        body.GetProperty("tools").GetRawText().Should().Be(
            """[{"type":"function","function":{"name":"read_file","description":"Reads a file.","parameters":{"type":"object","properties":{"path":{"type":"string"}},"required":["path"],"additionalProperties":false}}}]""");

        // A message of the model that only calls tools has no text; the protocol says so with null.
        messages[1].GetRawText().Should().Be(
            """{"role":"assistant","content":null,"tool_calls":[{"id":"call_1","type":"function","function":{"name":"read_file","arguments":"{\u0022path\u0022:\u0022README.md\u0022}"}}]}""");
        messages[2].GetRawText().Should().Be("""{"role":"tool","content":"Succeeded\n# Sample","tool_call_id":"call_1"}""");
        messages[3].GetProperty("content").GetString().Should().Be("Reading another one.");
        messages[3].GetProperty("tool_calls")[0].GetProperty("id").GetString().Should().Be("call_2");

        // A result without the identifier of its call still says that it answers a call.
        messages[4].GetProperty("tool_call_id").GetString().Should().BeEmpty();
    }

    [Fact]
    public async Task CompleteAsync_Should_SendNoTools_InTheTextProtocol()
    {
        var handler = createHandler("""{ "choices": [ { } ] }""");

        await createModel(handler).CompleteAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        // A request of the text protocol is the request that the provider sent before the native form existed.
        handler.RequestBody.Should().Be("""{"model":"model","messages":[{"role":"user","content":"Hi"}],"temperature":null,"max_tokens":null}""");
    }

    [Fact]
    public async Task CompleteAsync_Should_ReadTheCalls_WhateverTheyLeaveOut()
    {
        var body =
            """
            {
              "choices": [
                {
                  "message": {
                    "content": null,
                    "tool_calls": [
                      { "id": "call_1", "type": "function", "function": { "name": "read_file", "arguments": "{\"path\": \"README.md\"}" } },
                      { "type": "function", "function": { "name": "list_directory" } },
                      { "id": "call_3" }
                    ]
                  },
                  "finish_reason": "tool_calls"
                }
              ]
            }
            """;

        var actual = await createModel(createHandler(body)).CompleteAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.Content.Should().BeEmpty();
        actual.FinishReason.Should().Be(FinishReason.ToolCalls);
        actual.ToolCalls.Should().Equal(
            new NativeToolCall("call_1", "read_file", """{"path": "README.md"}"""),
            new NativeToolCall(string.Empty, "list_directory", string.Empty),
            new NativeToolCall("call_3", string.Empty, string.Empty));
    }

    [Fact]
    public async Task CompleteAsync_Should_ReadNoCalls_FromAnAnswerWithoutThem()
    {
        var actual = await createModel(createHandler("""{ "choices": [ { "message": { "content": "Hi" } } ] }"""))
            .CompleteAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.ToolCalls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("tool_calls")]
    [InlineData("function_call")]
    public async Task CompleteAsync_Should_MapTheFinishOfACall(string reason)
    {
        var actual = await createModel(createHandler($$"""{ "choices": [ { "finish_reason": "{{reason}}" } ] }"""))
            .CompleteAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.FinishReason.Should().Be(FinishReason.ToolCalls);
    }

    [Fact]
    public async Task CompleteAsync_Should_ReadTheCachedAndTheReasoningTokens()
    {
        var body =
            """
            {
              "choices": [ { } ],
              "usage": {
                "prompt_tokens": 448,
                "completion_tokens": 40,
                "prompt_tokens_details": { "cached_tokens": 256 },
                "completion_tokens_details": { "reasoning_tokens": 17 }
              }
            }
            """;

        var actual = await createModel(createHandler(body)).CompleteAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.Usage.Should().Be(new TokenUsage(448, 40) { CachedPromptTokens = 256, ReasoningTokens = 17 });
    }

    [Theory]
    [InlineData("""{ "prompt_tokens": 5, "completion_tokens": 2 }""")]
    [InlineData("""{ "prompt_tokens": 5, "completion_tokens": 2, "prompt_tokens_details": {}, "completion_tokens_details": {} }""")]
    public async Task CompleteAsync_Should_LeaveTheDetailsUnknown_When_TheServiceDoesNotReportThem(string usage)
    {
        var actual = await createModel(createHandler($$"""{ "choices": [ { } ], "usage": {{usage}} }"""))
            .CompleteAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        // A detail that the service does not report is unknown, not zero.
        actual.Usage!.CachedPromptTokens.Should().BeNull();
        actual.Usage.ReasoningTokens.Should().BeNull();
    }

    [Fact]
    public async Task StreamAsync_Should_YieldThePartsOfTheCalls()
    {
        var body =
            """
            data: {"choices":[{"delta":{"content":"","tool_calls":[{"id":"call_1","index":0,"type":"function","function":{"name":"read_file","arguments":""}}]}}]}

            data: {"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"arguments":"{\"path\": "}}]}}]}

            data: {"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"arguments":"\"README.md\"}"}}]}}]}

            data: {"choices":[{"delta":{"tool_calls":[{"index":1,"id":"call_2"}]}}]}

            data: {"choices":[{"delta":{},"finish_reason":"tool_calls"}]}

            data: [DONE]

            """;
        var chunks = new List<LanguageModelChunk>();

        await foreach (var chunk in createModel(createHandler(body)).StreamAsync(new("model", [new(ChatRole.User, "Hi")]), CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks[0].ToolCalls.Should().Equal(new ToolCallDelta(0, "call_1", "read_file", string.Empty));
        chunks[1].ToolCalls.Should().Equal(new ToolCallDelta(0, null, null, "{\"path\": "));
        chunks[3].ToolCalls.Should().Equal(new ToolCallDelta(1, "call_2", null, string.Empty));
        chunks[4].FinishReason.Should().Be(FinishReason.ToolCalls);
        ToolCallDelta.Assemble(chunks.SelectMany(chunk => chunk.ToolCalls)).Should().Equal(
            new NativeToolCall("call_1", "read_file", """{"path": "README.md"}"""),
            new NativeToolCall("call_2", string.Empty, "{}"));
    }

    private static StubHttpMessageHandler createHandler(string body) =>
        new(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    private static OpenAiCompatibleLanguageModel createModel(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:11434/v1/") }, new OpenAiCompatibleOptions { ApiKey = "test-key" });
}
