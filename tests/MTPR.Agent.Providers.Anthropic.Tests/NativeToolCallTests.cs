using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Providers.Anthropic.Options;
using MTPR.Agent.Providers.Anthropic.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Providers.Anthropic.Tests;

/// <summary>
/// The native form of the tool calls in the Messages API: tools with an input schema, tool_use blocks and tool_result blocks.
/// </summary>
public sealed class NativeToolCallTests : UnitTest
{
    private static readonly ToolDefinition readFile = new(
        "read_file",
        "Reads a file.",
        JsonElement.Parse("""{"type":"object","properties":{"path":{"type":"string"}}}"""));

    [Fact]
    public async Task CompleteAsync_Should_SendTheTools_TheCallsAndTheResultsOfAReplyInOneMessage()
    {
        var handler = createHandler("""{ "content": [ { "type": "text", "text": "Done." } ], "stop_reason": "end_turn" }""");
        var request = new LanguageModelRequest(
            "claude-sonnet",
            [
                new(ChatRole.System, "Instructions."),
                new(ChatRole.User, "Read the readme."),
                new(ChatRole.Assistant, string.Empty) { ToolCalls = [new("toolu_1", "read_file", """{"path":"README.md"}""")] },
                new(ChatRole.Tool, "Failed\nNo such file.") { ToolCallId = "toolu_1", ToolName = "read_file", IsError = true },
                new(ChatRole.Tool, "Succeeded\nok") { ToolName = "read_file" },
                new(ChatRole.Assistant, "Two more.")
                {
                    ToolCalls = [new("toolu_2", "read_file", "not json"), new("toolu_3", "read_file", "[1]")],
                },
                new(ChatRole.User, "Go on."),
            ])
        {
            Tools = [readFile],
        };

        await createModel(handler).CompleteAsync(request, CancellationToken.None);

        var body = JsonElement.Parse(handler.RequestBody!);
        var messages = body.GetProperty("messages");

        body.GetProperty("system").GetString().Should().Be("Instructions.");
        body.GetProperty("tools").GetRawText().Should().Be(
            """[{"name":"read_file","description":"Reads a file.","input_schema":{"type":"object","properties":{"path":{"type":"string"}}}}]""");
        messages[1].GetRawText().Should().Be(
            """{"role":"assistant","content":[{"type":"tool_use","id":"toolu_1","name":"read_file","input":{"path":"README.md"}}]}""");

        // The results of the calls of one reply follow it as one user message, and only a failure says that it is one.
        messages[2].GetRawText().Should().Be(
            """{"role":"user","content":[{"type":"tool_result","tool_use_id":"toolu_1","content":"Failed\nNo such file.","is_error":true},{"type":"tool_result","tool_use_id":"","content":"Succeeded\nok"}]}""");

        // The service reads the arguments of a call as an object, so arguments that are none go back as an empty one.
        messages[3].GetRawText().Should().Be(
            """{"role":"assistant","content":[{"type":"text","text":"Two more."},{"type":"tool_use","id":"toolu_2","name":"read_file","input":{}},{"type":"tool_use","id":"toolu_3","name":"read_file","input":{}}]}""");
        messages[4].GetRawText().Should().Be("""{"role":"user","content":"Go on."}""");
        messages.GetArrayLength().Should().Be(5);
    }

    [Fact]
    public async Task CompleteAsync_Should_SendNoTools_InTheTextProtocol()
    {
        var handler = createHandler("""{ "content": [] }""");

        await createModel(handler).CompleteAsync(new("claude-sonnet", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        handler.RequestBody.Should().NotContain("tools").And.Contain("""{"role":"user","content":"Hi"}""");
    }

    [Fact]
    public async Task CompleteAsync_Should_ReadTheCalls()
    {
        var body =
            """
            {
              "content": [
                { "type": "text", "text": "Reading." },
                { "type": "tool_use", "id": "toolu_1", "name": "read_file", "input": {"path":"README.md"} },
                { "type": "tool_use" }
              ],
              "stop_reason": "tool_use"
            }
            """;

        var actual = await createModel(createHandler(body)).CompleteAsync(new("claude-sonnet", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.Content.Should().Be("Reading.");
        actual.FinishReason.Should().Be(FinishReason.ToolCalls);
        actual.ToolCalls.Should().Equal(
            new NativeToolCall("toolu_1", "read_file", """{"path":"README.md"}"""),
            new NativeToolCall(string.Empty, string.Empty, "{}"));
    }

    [Fact]
    public async Task CompleteAsync_Should_CountTheTokensOfTheCache_AsPromptTokens()
    {
        var body =
            """
            {
              "content": [],
              "usage": { "input_tokens": 10, "output_tokens": 5, "cache_creation_input_tokens": 20, "cache_read_input_tokens": 30 }
            }
            """;

        var actual = await createModel(createHandler(body)).CompleteAsync(new("claude-sonnet", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        // The input tokens of the service leave out the tokens of its cache; every token that was sent counts.
        actual.Usage.Should().Be(new TokenUsage(60, 5) { CachedPromptTokens = 30 });
    }

    [Fact]
    public async Task CompleteAsync_Should_LeaveTheCacheUnknown_When_TheServiceDoesNotReportIt()
    {
        var actual = await createModel(createHandler("""{ "content": [], "usage": { "input_tokens": 10, "output_tokens": 5 } }"""))
            .CompleteAsync(new("claude-sonnet", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.Usage.Should().Be(new TokenUsage(10, 5));
        actual.Usage!.CachedPromptTokens.Should().BeNull();
    }

    [Fact]
    public async Task StreamAsync_Should_YieldThePartsOfTheCalls()
    {
        var body =
            """
            data: {"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}

            data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Reading."}}

            data: {"type":"content_block_start","index":1,"content_block":{"type":"tool_use","id":"toolu_1","name":"read_file","input":{}}}

            data: {"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"{\"path\":"}}

            data: {"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"\"README.md\"}"}}

            data: {"type":"content_block_delta","index":1,"delta":{"type":"signature_delta"}}

            data: {"type":"content_block_start","index":2}

            data: {"type":"message_delta","delta":{"stop_reason":"tool_use"}}

            data: {"type":"message_stop"}

            """;
        var chunks = new List<LanguageModelChunk>();

        await foreach (var chunk in createModel(createHandler(body)).StreamAsync(new("claude-sonnet", [new(ChatRole.User, "Hi")]), CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks.Select(chunk => chunk.ContentDelta).Should().Equal("Reading.", string.Empty, string.Empty, string.Empty, string.Empty);
        chunks[^1].FinishReason.Should().Be(FinishReason.ToolCalls);
        ToolCallDelta.Assemble(chunks.SelectMany(chunk => chunk.ToolCalls)).Should().Equal(
            new NativeToolCall("toolu_1", "read_file", """{"path":"README.md"}"""));
    }

    private static StubHttpMessageHandler createHandler(string body) =>
        new(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    private static AnthropicLanguageModel createModel(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.anthropic.com/v1/") }, new AnthropicOptions { ApiKey = "test-key" });
}
