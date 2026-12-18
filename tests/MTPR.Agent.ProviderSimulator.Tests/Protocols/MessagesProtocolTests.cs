using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

public sealed class MessagesProtocolTests : ProtocolTest
{
    private const string path = "/v1/messages";
    private const string minimalBody = """{ "model": "claude-sonnet-4-5", "max_tokens": 1024, "messages": [{ "role": "user", "content": "Hi" }] }""";

    private static readonly (string Name, string Value)[] headers = [("x-api-key", "sk-ant-test"), ("anthropic-version", "2023-06-01")];
    private static readonly MessagesProtocol protocol = new();
    private static readonly ProviderCall call = new("claude-sonnet-4-5", [new(ConversationMessage.User, "Hi")], Streamed: false, MaxOutputTokens: 1024, Parameters: "{}");

    [Fact]
    public void Root_Should_BeTheVersionOfTheApi()
    {
        protocol.Root.Should().Be("v1/");
    }

    [Fact]
    public void Read_Should_PutTheInstructionsInFrontOfTheConversation()
    {
        const string body =
            """
            {
              "model": "claude-sonnet-4-5",
              "system": "Be brief.\n\nBe kind.",
              "messages": [
                { "role": "user", "content": "Hi" },
                { "role": "assistant", "content": "Hello" },
                { "role": "user", "content": "Bye" }
              ],
              "max_tokens": 4096,
              "temperature": 1,
              "stream": true
            }
            """;

        var actual = protocol.Read(RequestOf(ProviderProfile.Anthropic, path, body, headers: headers));

        actual.Model.Should().Be("claude-sonnet-4-5");
        actual.Messages.Should().Equal(
            new(ConversationMessage.System, "Be brief.\n\nBe kind."),
            new(ConversationMessage.User, "Hi"),
            new(ConversationMessage.Assistant, "Hello"),
            new(ConversationMessage.User, "Bye"));
        actual.Streamed.Should().BeTrue();
        actual.StreamedAsEvents.Should().BeTrue();
        actual.UsageInStream.Should().BeFalse();
        actual.MaxOutputTokens.Should().Be(4096);
        actual.Parameters.Should().Be("""{"max_tokens":4096,"temperature":1,"stream":true}""");
    }

    [Fact]
    public void Read_Should_ReadARequestWithoutInstructions()
    {
        var actual = protocol.Read(RequestOf(ProviderProfile.Anthropic, path, minimalBody, headers: headers));

        actual.Messages.Should().Equal(new ConversationMessage(ConversationMessage.User, "Hi"));
        actual.Streamed.Should().BeFalse();
        actual.MaxOutputTokens.Should().Be(1024);
    }

    [Theory]
    [InlineData("x-api-key", 401, "x-api-key header is required")]
    [InlineData("anthropic-version", 400, "anthropic-version: header is required")]
    public void Read_Should_RejectARequestWithoutTheKeyOrTheVersion(string missing, int status, string expected)
    {
        (string Name, string Value)[] without = [.. headers.Where(header => header.Name != missing)];
        (string Name, string Value)[] blank = [.. without, (missing, "  ")];

        foreach (var sent in new[] { without, blank })
        {
            var actual = () => protocol.Read(RequestOf(ProviderProfile.Anthropic, path, minimalBody, headers: sent));

            actual.Should().Throw<ProtocolRejection>().WithMessage(expected).Which.Status.Should().Be(status);
        }
    }

    [Theory]
    [InlineData("/v1/message", "POST", 404, "The path '/v1/message' is not a path of this API.")]
    [InlineData("/v1/messages", "PUT", 405, "The method PUT is not allowed on the path '/v1/messages'.")]
    public void Read_Should_RejectAnotherPathAndAnotherMethod(string requestPath, string method, int status, string expected)
    {
        var actual = () => protocol.Read(RequestOf(ProviderProfile.Anthropic, requestPath, minimalBody, method, headers));

        actual.Should().Throw<ProtocolRejection>().WithMessage(expected).Which.Status.Should().Be(status);
    }

    [Theory]
    [InlineData("[]", "The body of the request must be a JSON object.")]
    [InlineData("""{ "max_tokens": 10, "messages": [{ "role": "user", "content": "Hi" }] }""", "The field 'model' is required.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }] }""", "max_tokens: Field required")]
    [InlineData("""{ "model": "m", "max_tokens": null, "messages": [{ "role": "user", "content": "Hi" }] }""", "max_tokens: Field required")]
    [InlineData("""{ "model": "m", "max_tokens": -1, "messages": [{ "role": "user", "content": "Hi" }] }""", "The field 'max_tokens' must be a whole number greater than zero.")]
    [InlineData("""{ "model": "m", "max_tokens": 10 }""", "The field 'messages' must be a list that is not empty.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [1] }""", "The field 'messages[0]' must be a JSON object.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "system", "content": "Hi" }] }""", "The role 'system' of 'messages[0]' is not one of 'user' and 'assistant'.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user" }] }""", "The field 'content' is required.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": [{ "type": "image" }] }] }""", "The block 'messages[0].content[0]' of the type 'image' is not text, a tool_use of the assistant or a tool_result of the user. The simulator reads these only.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": [{ "type": "tool_use", "id": "t", "name": "f" }] }] }""", "The block 'messages[0].content[0]' of the type 'tool_use' is not text, a tool_use of the assistant or a tool_result of the user. The simulator reads these only.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": [] }] }""", "The field 'content' must be a list that is not empty.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": [1] }] }""", "The field 'messages[0].content[0]' must be a JSON object.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": [{ "type": "tool_result", "tool_use_id": "t", "content": [1] }] }] }""", "A block of a tool_result must be a JSON object.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "system": [{ "type": "text", "text": "Hi" }], "messages": [{ "role": "user", "content": "Hi" }] }""", "The field 'system' must be a string. The simulator reads text only.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": "Hi" }], "temperature": 1.5 }""", "The field 'temperature' must be a number from 0 to 1.")]
    [InlineData("""{ "model": "m", "max_tokens": 10, "messages": [{ "role": "user", "content": "Hi" }], "stream": 1 }""", "The field 'stream' must be true or false.")]
    public void Read_Should_RejectABodyWithAnotherForm(string body, string expected)
    {
        var actual = () => protocol.Read(RequestOf(ProviderProfile.Anthropic, path, body, headers: headers));

        actual.Should().Throw<ProtocolRejection>().WithMessage(expected).Which.Status.Should().Be(400);
    }

    [Fact]
    public void Complete_Should_WriteAMessage()
    {
        var actual = JsonElement.Parse(protocol.Complete(call, Answered));

        actual.GetProperty("id").GetString().Should().Be("msg_sim_7");
        actual.GetProperty("type").GetString().Should().Be("message");
        actual.GetProperty("role").GetString().Should().Be("assistant");
        actual.GetProperty("model").GetString().Should().Be("claude-sonnet-4-5");
        actual.GetProperty("content").GetRawText().Should().Be("""[{"type":"text","text":"Hello, world!"}]""");
        actual.GetProperty("stop_reason").GetString().Should().Be("end_turn");
        actual.GetProperty("stop_sequence").ValueKind.Should().Be(JsonValueKind.Null);
        actual.GetProperty("usage").GetRawText().Should().Be("""{"input_tokens":12,"output_tokens":4}""");
    }

    [Theory]
    [InlineData(AnswerFinish.Stop, "end_turn")]
    [InlineData(AnswerFinish.Length, "max_tokens")]
    [InlineData(AnswerFinish.Filter, "refusal")]
    public void Complete_Should_NameTheReasonOfTheEnd(AnswerFinish finish, string expected)
    {
        var completion = Answered with { Finish = finish };

        JsonElement.Parse(protocol.Complete(call, completion)).GetProperty("stop_reason").GetString().Should().Be(expected);
        DataOf(protocol.StreamEnd(call, completion))[1].GetProperty("delta").GetProperty("stop_reason").GetString().Should().Be(expected);
    }

    [Fact]
    public void Stream_Should_SendTheEventsOfAMessageInTheirOrder()
    {
        string[] frames =
        [
            .. protocol.StreamStart(call, Answered),
            protocol.StreamPiece(call, Answered, "Hello, "),
            protocol.StreamPiece(call, Answered, "world!"),
            .. protocol.StreamEnd(call, Answered),
        ];

        frames.Should().AllSatisfy(frame => frame.Should().StartWith("event: ").And.EndWith("\n\n"));
        EventsOf(frames).Should().Equal(
            "message_start", "content_block_start", "ping", "content_block_delta", "content_block_delta", "content_block_stop", "message_delta", "message_stop");

        var events = DataOf(frames);

        // Every event names its type in its data as well, which is what the provider of the agent reads.
        events.Select(streamEvent => streamEvent.GetProperty("type").GetString()).Should().Equal(EventsOf(frames));

        var message = events[0].GetProperty("message");

        message.GetProperty("id").GetString().Should().Be("msg_sim_7");
        message.GetProperty("content").GetArrayLength().Should().Be(0);
        message.GetProperty("stop_reason").ValueKind.Should().Be(JsonValueKind.Null);
        message.GetProperty("usage").GetRawText().Should().Be("""{"input_tokens":12,"output_tokens":0}""");
        events[1].GetProperty("content_block").GetRawText().Should().Be("""{"type":"text","text":""}""");
        events[3].GetProperty("index").GetInt32().Should().Be(0);
        events[3].GetProperty("delta").GetRawText().Should().Be("""{"type":"text_delta","text":"Hello, "}""");
        events[4].GetProperty("delta").GetProperty("text").GetString().Should().Be("world!");
        events[5].GetProperty("index").GetInt32().Should().Be(0);
        events[6].GetProperty("delta").GetRawText().Should().Be("""{"stop_reason":"end_turn","stop_sequence":null}""");
        events[6].GetProperty("usage").GetRawText().Should().Be("""{"output_tokens":4}""");
    }

    [Theory]
    [InlineData(400, "invalid_request_error")]
    [InlineData(401, "authentication_error")]
    [InlineData(403, "permission_error")]
    [InlineData(404, "not_found_error")]
    [InlineData(405, "invalid_request_error")]
    [InlineData(413, "request_too_large")]
    [InlineData(429, "rate_limit_error")]
    [InlineData(500, "api_error")]
    [InlineData(503, "api_error")]
    [InlineData(529, "overloaded_error")]
    public void Error_Should_WriteTheErrorOfTheApi(int status, string type)
    {
        var actual = protocol.Error(status, "It failed.", retryAfterSeconds: 7);

        actual.Status.Should().Be(status);
        actual.RetryAfterSeconds.Should().Be(7);
        actual.Body.Should().Be($$"""{"type":"error","error":{"type":"{{type}}","message":"It failed."},"request_id":"req_sim"}""");
        protocol.Error(status, "It failed.").RetryAfterSeconds.Should().BeNull();
    }

    [Fact]
    public void TooLong_Should_WriteTheRefusalOfAPromptThatIsTooLong()
    {
        var actual = protocol.TooLong(promptTokens: 205_000, limit: 200_000);

        actual.Status.Should().Be(400);

        var error = JsonElement.Parse(actual.Body).GetProperty("error");

        error.GetProperty("type").GetString().Should().Be("invalid_request_error");
        error.GetProperty("message").GetString().Should().Be("prompt is too long: 205000 tokens > 200000 maximum");
    }
}
