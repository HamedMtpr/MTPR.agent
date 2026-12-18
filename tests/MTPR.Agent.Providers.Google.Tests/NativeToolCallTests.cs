using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Providers.Google.Options;
using MTPR.Agent.Providers.Google.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Providers.Google.Tests;

/// <summary>
/// The native form of the tool calls in the Gemini API: function declarations, functionCall parts and functionResponse parts.
/// </summary>
public sealed class NativeToolCallTests : UnitTest
{
    private static readonly ToolDefinition readFile = new(
        "read_file",
        "Reads a file.",
        JsonElement.Parse("""{"type":"object","properties":{"path":{"type":"string"}},"additionalProperties":false}"""));

    [Fact]
    public async Task CompleteAsync_Should_SendTheTools_TheCallsAndTheResultsOfAReplyInOneEntry()
    {
        var handler = createHandler("""{ "candidates": [ { "content": { "parts": [ { "text": "Done." } ] }, "finishReason": "STOP" } ] }""");
        var request = new LanguageModelRequest(
            "gemini-pro",
            [
                new(ChatRole.User, "Read the readme."),
                new(ChatRole.Assistant, string.Empty)
                {
                    ToolCalls = [new NativeToolCall("call_1", "read_file", """{"path":"README.md"}""") { Signature = "sig" }],
                },
                new(ChatRole.Tool, "Failed\nNo such file.") { ToolCallId = "call_1", ToolName = "read_file", IsError = true },
                new(ChatRole.Tool, "Succeeded\nok") { ToolCallId = string.Empty },
                new(ChatRole.Assistant, "More.") { ToolCalls = [new(string.Empty, "read_file", "not json"), new(string.Empty, "read_file", "[1]")] },
                new(ChatRole.User, "Go on."),
            ])
        {
            Tools = [readFile],
        };

        await createModel(handler).CompleteAsync(request, CancellationToken.None);

        var body = JsonElement.Parse(handler.RequestBody!);
        var contents = body.GetProperty("contents");

        // The schema goes as it is: the field of the declaration takes JSON schema with additionalProperties.
        body.GetProperty("tools").GetRawText().Should().Be(
            """[{"functionDeclarations":[{"name":"read_file","description":"Reads a file.","parametersJsonSchema":{"type":"object","properties":{"path":{"type":"string"}},"additionalProperties":false}}]}]""");
        contents[1].GetRawText().Should().Be(
            """{"role":"model","parts":[{"functionCall":{"id":"call_1","name":"read_file","args":{"path":"README.md"}},"thoughtSignature":"sig"}]}""");

        // The results of the calls of one reply follow it as one entry. A call without an identifier is answered without one.
        contents[2].GetRawText().Should().Be(
            """{"role":"user","parts":[{"functionResponse":{"id":"call_1","name":"read_file","response":{"error":"Failed\nNo such file."}}},{"functionResponse":{"name":"","response":{"output":"Succeeded\nok"}}}]}""");
        contents[3].GetRawText().Should().Be(
            """{"role":"model","parts":[{"text":"More."},{"functionCall":{"name":"read_file","args":{}}},{"functionCall":{"name":"read_file","args":{}}}]}""");
        contents[4].GetRawText().Should().Be("""{"role":"user","parts":[{"text":"Go on."}]}""");
        contents.GetArrayLength().Should().Be(5);
    }

    [Fact]
    public async Task CompleteAsync_Should_SendNoTools_InTheTextProtocol()
    {
        var handler = createHandler("""{ "candidates": [] }""");

        await createModel(handler).CompleteAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        handler.RequestBody.Should().NotContain("tools").And.Contain("""{"role":"user","parts":[{"text":"Hi"}]}""");
    }

    [Fact]
    public async Task CompleteAsync_Should_ReadTheCalls_WithTheirSignatures()
    {
        var body =
            """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "text": "Reading." },
                      { "functionCall": { "id": "call_1", "name": "read_file", "args": {"path":"README.md"} }, "thoughtSignature": "sig" },
                      { "functionCall": { "name": "list_directory" } }
                    ]
                  },
                  "finishReason": "STOP"
                }
              ]
            }
            """;

        var actual = await createModel(createHandler(body)).CompleteAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        // The service ends an answer that calls functions as it ends any other answer; the calls say why the model stopped.
        actual.Content.Should().Be("Reading.");
        actual.FinishReason.Should().Be(FinishReason.ToolCalls);
        actual.ToolCalls.Should().Equal(
            new NativeToolCall("call_1", "read_file", """{"path":"README.md"}""") { Signature = "sig" },
            new NativeToolCall(string.Empty, "list_directory", "{}"));
    }

    [Theory]
    [InlineData("""{ "candidates": [] }""")]
    [InlineData("""{ "candidates": [ {} ] }""")]
    public async Task CompleteAsync_Should_ReadNoCalls_FromAnAnswerWithoutContent(string body)
    {
        var actual = await createModel(createHandler(body)).CompleteAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        actual.ToolCalls.Should().BeEmpty();
        actual.FinishReason.Should().Be(FinishReason.Unknown);
    }

    [Theory]
    [InlineData("SAFETY", FinishReason.ContentFilter)]
    [InlineData("MAX_TOKENS", FinishReason.Length)]
    public async Task CompleteAsync_Should_KeepTheReasonOfTheService_When_ItEndedAnAnswerWithCallsOtherwiseThanWithStop(string reason, FinishReason expected)
    {
        var body =
            """
            { "candidates": [ { "content": { "parts": [ { "functionCall": { "name": "read_file", "args": {"path":"a"} } } ] }, "finishReason": "REASON" } ] }
            """.Replace("REASON", reason, StringComparison.Ordinal);

        var actual = await createModel(createHandler(body)).CompleteAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        // An answer that a filter withheld is never taken for calls, however many calls it holds.
        actual.FinishReason.Should().Be(expected);
        actual.ToolCalls.Should().ContainSingle();
    }

    [Fact]
    public async Task CompleteAsync_Should_CountTheThoughts_AsCompletionTokens()
    {
        var body =
            """
            {
              "candidates": [],
              "usageMetadata": { "promptTokenCount": 100, "candidatesTokenCount": 20, "cachedContentTokenCount": 64, "thoughtsTokenCount": 30 }
            }
            """;

        var actual = await createModel(createHandler(body)).CompleteAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None);

        // The thoughts are generated and charged as the answer is, so they count as completion tokens, and they are reasoning.
        actual.Usage.Should().Be(new TokenUsage(100, 50) { CachedPromptTokens = 64, ReasoningTokens = 30 });
    }

    [Fact]
    public async Task StreamAsync_Should_NumberTheCallsOfTheWholeStream()
    {
        var body =
            """
            data: {"candidates":[{"content":{"parts":[{"text":"Reading."}]}}]}

            data: {"candidates":[{"content":{"parts":[{"functionCall":{"id":"call_1","name":"read_file","args":{"path":"a"}},"thoughtSignature":"sig"},{"functionCall":{"name":"read_file","args":{"path":"b"}}}]}}]}

            data: {"candidates":[{"content":{"parts":[{"functionCall":{"name":"read_file"}}]},"finishReason":"STOP"}]}

            """;
        var chunks = new List<LanguageModelChunk>();

        await foreach (var chunk in createModel(createHandler(body)).StreamAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks[0].ToolCalls.Should().BeEmpty();
        chunks[1].ToolCalls.Should().Equal(
            new ToolCallDelta(0, "call_1", "read_file", """{"path":"a"}""") { Signature = "sig" },
            new ToolCallDelta(1, string.Empty, "read_file", """{"path":"b"}"""));
        chunks[2].ToolCalls.Should().Equal(new ToolCallDelta(2, string.Empty, "read_file", "{}"));

        // The stream ends as the complete answer does: the model stopped to call tools.
        chunks.Select(chunk => chunk.FinishReason).Should().Equal(null, null, FinishReason.ToolCalls);
    }

    [Theory]
    [InlineData("STOP", FinishReason.ToolCalls)]
    [InlineData("SAFETY", FinishReason.ContentFilter)]
    public async Task StreamAsync_Should_EndWithTheReasonOfTheCompleteAnswer_When_TheCallsCameInAnEarlierEvent(string reason, FinishReason expected)
    {
        var body =
            """
            data: {"candidates":[{"content":{"parts":[{"functionCall":{"name":"read_file","args":{"path":"a"}}}]}}]}

            data: {"candidates":[{"content":{"parts":[{"text":""}]},"finishReason":"REASON"}]}

            """.Replace("REASON", reason, StringComparison.Ordinal);
        var chunks = new List<LanguageModelChunk>();

        await foreach (var chunk in createModel(createHandler(body)).StreamAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks.Select(chunk => chunk.FinishReason).Should().Equal(null, expected);
    }

    [Fact]
    public async Task StreamAsync_Should_EndWithStop_When_TheStreamHoldsNoCall()
    {
        var body =
            """
            data: {"candidates":[{"content":{"parts":[{"text":"Done."}]},"finishReason":"STOP"}]}

            """;
        var chunks = new List<LanguageModelChunk>();

        await foreach (var chunk in createModel(createHandler(body)).StreamAsync(new("gemini-pro", [new(ChatRole.User, "Hi")]), CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks.Should().ContainSingle().Which.FinishReason.Should().Be(FinishReason.Stop);
    }

    private static StubHttpMessageHandler createHandler(string body) =>
        new(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    private static GoogleLanguageModel createModel(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/v1beta/") }, new GoogleOptions { ApiKey = "test-key" });
}
