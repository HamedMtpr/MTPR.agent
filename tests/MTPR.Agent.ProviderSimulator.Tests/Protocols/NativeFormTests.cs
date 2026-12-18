using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

/// <summary>
/// The native form of the tool calls in the three protocols: a request offers tools, the calls and their results are reduced to the text form
/// that a responder reads, and the calls of an answer go back in the form of the protocol.
/// </summary>
public sealed class NativeFormTests : ProtocolTest
{
    private static readonly CompletionCall listFiles = new("call_2_1", "list_directory", """{"path":"."}""");
    private static readonly CompletionCall readNotes = new("call_2_2", "read_file", """{"path":"docs/notes.md"}""");
    private static readonly Completion calling = Answered with { Text = string.Empty, Calls = [listFiles, readNotes] };
    private static readonly ProviderCall call = new("m", [new(ConversationMessage.User, "Hi")], Streamed: true, MaxOutputTokens: null, Parameters: "{}");

    [Fact]
    public void ChatCompletions_Should_ReduceTheCallsAndTheResults_ToTheTextForm()
    {
        const string body =
            """
            {
              "model": "deepseek-v4.1-flash",
              "messages": [
                { "role": "user", "content": "List the files." },
                { "role": "assistant", "content": null, "tool_calls": [{ "id": "call_1_1", "type": "function", "function": { "name": "list_directory", "arguments": "{\"path\":\".\"}" } }] },
                { "role": "tool", "tool_call_id": "call_1_1", "content": "Succeeded\nREADME.md" },
                { "role": "assistant", "content": "Reading.", "tool_calls": [] }
              ],
              "tools": [{ "type": "function", "function": { "name": "list_directory", "description": "Lists.", "parameters": {"type":"object"} } }]
            }
            """;

        var actual = new ChatCompletionsProtocol().Read(RequestOf(ProviderProfile.GapGpt, "/v1/chat/completions", body, headers: [("Authorization", "Bearer sk")]));

        actual.Messages.Should().Equal(
            new(ConversationMessage.User, "List the files."),
            new(ConversationMessage.Assistant, "```tool_call\n{\"id\":\"call_1_1\",\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}\n```"),
            new(ConversationMessage.Tool, "<tool_result id=\"call_1_1\">\nSucceeded\nREADME.md\n</tool_result>"),
            new(ConversationMessage.Assistant, "Reading."));
        actual.Tools.Should().Equal(new OfferedTool("list_directory", "Lists.", """{"type":"object"}"""));
        actual.Parameters.Should().Contain("\"tools\":");
    }

    [Fact]
    public void ChatCompletions_Should_WriteTheCallsOfAnAnswer()
    {
        var protocol = new ChatCompletionsProtocol();

        var withoutText = JsonElement.Parse(protocol.Complete(call, calling)).GetProperty("choices")[0];
        var withText = JsonElement.Parse(protocol.Complete(call, calling with { Text = "Looking." })).GetProperty("choices")[0];
        var cut = JsonElement.Parse(protocol.Complete(call, calling with { Finish = AnswerFinish.Length })).GetProperty("choices")[0];

        // A message that only calls tools has no text, and the service says so with null.
        withoutText.GetProperty("message").GetProperty("content").ValueKind.Should().Be(JsonValueKind.Null);
        withoutText.GetProperty("message").GetProperty("tool_calls").GetRawText().Should().Be(
            """[{"id":"call_2_1","type":"function","function":{"name":"list_directory","arguments":"{\"path\":\".\"}"}},{"id":"call_2_2","type":"function","function":{"name":"read_file","arguments":"{\"path\":\"docs/notes.md\"}"}}]""");
        withoutText.GetProperty("finish_reason").GetString().Should().Be("tool_calls");
        withText.GetProperty("message").GetProperty("content").GetString().Should().Be("Looking.");
        cut.GetProperty("finish_reason").GetString().Should().Be("length");
    }

    [Fact]
    public void ChatCompletions_Should_StreamEveryCall_InTwoChunks()
    {
        var data = DataOf(new ChatCompletionsProtocol().StreamEnd(call, calling));

        data.Select(chunk => chunk.GetProperty("choices")[0].GetProperty("delta").GetRawText()).Should().Equal(
            """{"tool_calls":[{"index":0,"id":"call_2_1","type":"function","function":{"name":"list_directory","arguments":""}}]}""",
            """{"tool_calls":[{"index":0,"function":{"arguments":"{\"path\":\".\"}"}}]}""",
            """{"tool_calls":[{"index":1,"id":"call_2_2","type":"function","function":{"name":"read_file","arguments":""}}]}""",
            """{"tool_calls":[{"index":1,"function":{"arguments":"{\"path\":\"docs/notes.md\"}"}}]}""",
            "{}");
        data[^1].GetProperty("choices")[0].GetProperty("finish_reason").GetString().Should().Be("tool_calls");
    }

    [Fact]
    public void Messages_Should_ReduceTheBlocksOfTheCallsAndOfTheResults_ToTheTextForm()
    {
        const string body =
            """
            {
              "model": "claude-sonnet",
              "max_tokens": 100,
              "messages": [
                { "role": "user", "content": "List the files." },
                { "role": "assistant", "content": [{ "type": "text", "text": "Listing." }, { "type": "tool_use", "id": "toolu_1", "name": "list_directory", "input": {"path":"."} }, { "type": "tool_use", "id": "toolu_2", "name": "read_file" }] },
                { "role": "user", "content": [
                  { "type": "tool_result", "tool_use_id": "toolu_1", "content": "Succeeded\nREADME.md" },
                  { "type": "tool_result", "tool_use_id": "toolu_2", "content": [{ "type": "text", "text": "Failed\n" }, { "type": "text", "text": "No such file." }], "is_error": true },
                  { "type": "tool_result", "tool_use_id": "toolu_3" },
                  { "type": "text", "text": "Go on." }
                ] },
                { "role": "assistant", "content": [{ "type": "text", "text": "Done." }] },
                { "role": "user", "content": [{ "type": "tool_result", "tool_use_id": "toolu_4", "content": "ok" }] }
              ],
              "tools": [{ "name": "list_directory", "description": "Lists.", "input_schema": {"type":"object"} }]
            }
            """;

        var actual = new MessagesProtocol().Read(RequestOf(ProviderProfile.Anthropic, "/v1/messages", body, headers: [("x-api-key", "k"), ("anthropic-version", "2023-06-01")]));

        actual.Messages.Should().Equal(
            new(ConversationMessage.User, "List the files."),
            new(
                ConversationMessage.Assistant,
                "Listing.\n\n```tool_call\n{\"id\":\"toolu_1\",\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}\n```\n\n```tool_call\n{\"id\":\"toolu_2\",\"name\":\"read_file\",\"arguments\":{}}\n```"),
            new(ConversationMessage.Tool, "<tool_result id=\"toolu_1\">\nSucceeded\nREADME.md\n</tool_result>"),
            new(ConversationMessage.Tool, "<tool_result id=\"toolu_2\">\nFailed\nNo such file.\n</tool_result>"),
            new(ConversationMessage.Tool, "<tool_result id=\"toolu_3\">\n\n</tool_result>"),
            new(ConversationMessage.User, "Go on."),
            new(ConversationMessage.Assistant, "Done."),
            new(ConversationMessage.Tool, "<tool_result id=\"toolu_4\">\nok\n</tool_result>"));
        actual.Tools.Should().ContainSingle().Which.Name.Should().Be("list_directory");
    }

    [Fact]
    public void Messages_Should_WriteTheCallsOfAnAnswer_AsToolUseBlocks()
    {
        var protocol = new MessagesProtocol();

        var withoutText = JsonElement.Parse(protocol.Complete(call, calling));
        var withText = JsonElement.Parse(protocol.Complete(call, calling with { Text = "Looking." }));
        var cut = JsonElement.Parse(protocol.Complete(call, calling with { Finish = AnswerFinish.Length }));

        withoutText.GetProperty("content").GetRawText().Should().Be(
            """[{"type":"tool_use","id":"call_2_1","name":"list_directory","input":{"path":"."}},{"type":"tool_use","id":"call_2_2","name":"read_file","input":{"path":"docs/notes.md"}}]""");
        withoutText.GetProperty("stop_reason").GetString().Should().Be("tool_use");
        withText.GetProperty("content")[0].GetRawText().Should().Be("""{"type":"text","text":"Looking."}""");
        withText.GetProperty("content").GetArrayLength().Should().Be(3);
        cut.GetProperty("stop_reason").GetString().Should().Be("max_tokens");
    }

    [Fact]
    public void Messages_Should_StreamEveryCall_AsABlockOfItsOwn()
    {
        var frames = new MessagesProtocol().StreamEnd(call, calling with { Calls = [listFiles] }).ToList();

        EventsOf(frames).Should().Equal("content_block_stop", "content_block_start", "content_block_delta", "content_block_stop", "message_delta", "message_stop");

        var data = DataOf(frames);

        data[1].GetProperty("index").GetInt32().Should().Be(1);
        data[1].GetProperty("content_block").GetRawText().Should().Be("""{"type":"tool_use","id":"call_2_1","name":"list_directory","input":{}}""");
        data[2].GetProperty("delta").GetRawText().Should().Be("""{"type":"input_json_delta","partial_json":"{\"path\":\".\"}"}""");
        data[4].GetProperty("delta").GetProperty("stop_reason").GetString().Should().Be("tool_use");
    }

    [Fact]
    public void GenerateContent_Should_ReduceTheFunctionCallsAndTheResponses_ToTheTextForm()
    {
        const string body =
            """
            {
              "contents": [
                { "role": "user", "parts": [{ "text": "List the files." }] },
                { "role": "model", "parts": [{ "text": "Listing." }, { "functionCall": { "id": "c1", "name": "list_directory", "args": {"path":"."} }, "thoughtSignature": "sig" }, { "functionCall": { "name": "read_file" } }] },
                { "role": "user", "parts": [
                  { "functionResponse": { "id": "c1", "name": "list_directory", "response": { "output": "Succeeded\nREADME.md" } } },
                  { "functionResponse": { "name": "read_file", "response": { "error": "Failed\nNo such file." } } },
                  { "functionResponse": { "name": "read_file", "response": { "other": 1 } } },
                  { "text": "Go on." }
                ] },
                { "role": "user", "parts": [{ "functionResponse": { "name": "read_file", "response": { "output": "ok" } } }] }
              ],
              "tools": [{ "functionDeclarations": [{ "name": "list_directory", "description": "Lists.", "parametersJsonSchema": {"type":"object"} }] }]
            }
            """;

        var actual = new GenerateContentProtocol().Read(RequestOf(ProviderProfile.Google, "/v1beta/models/gemini:generateContent", body, headers: [("x-goog-api-key", "k")]));

        actual.Messages.Should().Equal(
            new(ConversationMessage.User, "List the files."),
            new(
                ConversationMessage.Assistant,
                "Listing.\n\n```tool_call\n{\"id\":\"c1\",\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}\n```\n\n```tool_call\n{\"name\":\"read_file\",\"arguments\":{}}\n```"),
            new(ConversationMessage.Tool, "<tool_result id=\"c1\" name=\"list_directory\">\nSucceeded\nREADME.md\n</tool_result>"),
            new(ConversationMessage.Tool, "<tool_result name=\"read_file\">\nFailed\nNo such file.\n</tool_result>"),
            new(ConversationMessage.Tool, "<tool_result name=\"read_file\">\n{ \"other\": 1 }\n</tool_result>"),
            new(ConversationMessage.User, "Go on."),
            new(ConversationMessage.Tool, "<tool_result name=\"read_file\">\nok\n</tool_result>"));
        actual.Tools.Should().ContainSingle().Which.Name.Should().Be("list_directory");
    }

    [Fact]
    public void GenerateContent_Should_RejectAFunctionResponseWithoutAResponse()
    {
        const string body = """{ "contents": [{ "role": "user", "parts": [{ "functionResponse": { "name": "f" } }] }] }""";

        var actual = () => new GenerateContentProtocol().Read(RequestOf(ProviderProfile.Google, "/v1beta/models/gemini:generateContent", body, headers: [("x-goog-api-key", "k")]));

        actual.Should().Throw<ProtocolRejection>().WithMessage("A functionResponse needs a response object.").Which.Status.Should().Be(400);
    }

    [Fact]
    public void GenerateContent_Should_WriteTheCallsOfAnAnswer_AsFunctionCallParts()
    {
        var protocol = new GenerateContentProtocol();

        var withoutText = JsonElement.Parse(protocol.Complete(call, calling)).GetProperty("candidates")[0];
        var withText = JsonElement.Parse(protocol.Complete(call, calling with { Text = "Looking." })).GetProperty("candidates")[0];

        withoutText.GetProperty("content").GetProperty("parts").GetRawText().Should().Be(
            """[{"functionCall":{"id":"call_2_1","name":"list_directory","args":{"path":"."}}},{"functionCall":{"id":"call_2_2","name":"read_file","args":{"path":"docs/notes.md"}}}]""");
        withoutText.GetProperty("finishReason").GetString().Should().Be("STOP");
        withText.GetProperty("content").GetProperty("parts")[0].GetRawText().Should().Be("""{"text":"Looking."}""");
    }

    [Fact]
    public void GenerateContent_Should_StreamTheCalls_WithTheLastPart()
    {
        var sse = call with { StreamedAsEvents = true };
        var protocol = new GenerateContentProtocol();

        var piece = DataOf([protocol.StreamPiece(sse, calling, "Looking.")]);
        var last = DataOf(protocol.StreamEnd(sse, calling with { Calls = [listFiles] }));

        piece[0].GetProperty("candidates")[0].GetProperty("content").GetProperty("parts").GetRawText().Should().Be("""[{"text":"Looking."}]""");
        last[0].GetProperty("candidates")[0].GetProperty("content").GetProperty("parts").GetRawText().Should().Be(
            """[{"functionCall":{"id":"call_2_1","name":"list_directory","args":{"path":"."}}}]""");
    }
}
