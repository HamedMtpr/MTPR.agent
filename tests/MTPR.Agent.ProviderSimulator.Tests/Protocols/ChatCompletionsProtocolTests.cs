using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

public sealed class ChatCompletionsProtocolTests : ProtocolTest
{
    private const string path = "/v1/chat/completions";
    private const string minimalBody = """{ "model": "gpt-4o", "messages": [{ "role": "user", "content": "Hi" }] }""";

    private static readonly (string Name, string Value)[] key = [("Authorization", "Bearer sk-test")];
    private static readonly ChatCompletionsProtocol protocol = new();
    private static readonly ProviderCall call = new("gpt-4o", [new(ConversationMessage.User, "Hi")], Streamed: false, MaxOutputTokens: null, Parameters: "{}");

    [Fact]
    public void Root_Should_BeTheVersionOfTheApi()
    {
        protocol.Root.Should().Be("v1/");
    }

    [Fact]
    public void Read_Should_ReduceARequestToItsConversationAndItsSettings()
    {
        const string body =
            """
            {
              "model": "gpt-4o",
              "messages": [
                { "role": "system", "content": "Be brief." },
                { "role": "developer", "content": "Answer in English." },
                { "role": "user", "content": "Hi" },
                { "role": "assistant", "content": "" }
              ],
              "temperature": 0.5,
              "max_tokens": 200,
              "stream": true,
              "stream_options": { "include_usage": true },
              "user": "someone"
            }
            """;

        var actual = protocol.Read(RequestOf(ProviderProfile.OpenAi, path, body, headers: key));

        actual.Model.Should().Be("gpt-4o");
        actual.Messages.Should().Equal(
            new(ConversationMessage.System, "Be brief."),
            new(ConversationMessage.System, "Answer in English."),
            new(ConversationMessage.User, "Hi"),
            new(ConversationMessage.Assistant, string.Empty));
        actual.Streamed.Should().BeTrue();
        actual.StreamedAsEvents.Should().BeTrue();
        actual.UsageInStream.Should().BeTrue();
        actual.MaxOutputTokens.Should().Be(200);
        actual.Parameters.Should().Be("""{"temperature":0.5,"max_tokens":200,"stream":true,"stream_options":{"include_usage":true},"user":"someone"}""");
    }

    [Fact]
    public void Read_Should_ReadTheRequestOfTheAgent_WhichSendsItsMissingSettingsAsNull()
    {
        const string body = """{ "model": "gpt-4o", "messages": [{ "role": "user", "content": "Hi" }], "temperature": null, "max_tokens": null }""";

        var actual = protocol.Read(RequestOf(ProviderProfile.GapGpt, path, body, headers: key));

        actual.Streamed.Should().BeFalse();
        actual.UsageInStream.Should().BeFalse();
        actual.MaxOutputTokens.Should().BeNull();
        actual.Parameters.Should().Be("""{"temperature":null,"max_tokens":null}""");
    }

    [Fact]
    public void Read_Should_PreferTheNewNameOfTheTokenLimit()
    {
        const string body = """{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "max_tokens": 5, "max_completion_tokens": 9, "stream_options": null }""";

        protocol.Read(RequestOf(ProviderProfile.OpenAi, path, body, headers: key)).MaxOutputTokens.Should().Be(9);
    }

    [Theory]
    [InlineData("bearer sk-lower-case-scheme")]
    [InlineData("Bearer   sk-with-spaces  ")]
    public void Read_Should_AcceptAKeyThatIsSentAsABearerToken(string authorization)
    {
        var actual = protocol.Read(RequestOf(ProviderProfile.OpenAi, path, minimalBody, headers: [("Authorization", authorization)]));

        actual.Model.Should().Be("gpt-4o");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer")]
    [InlineData("Bearer    ")]
    [InlineData("Basic dXNlcjpwYXNz")]
    [InlineData("sk-without-a-scheme")]
    public void Read_Should_RejectARequestWithoutAKey_When_TheProviderNeedsOne(string? authorization)
    {
        (string Name, string Value)[] headers = authorization is null ? [] : [("Authorization", authorization)];

        foreach (var profile in new[] { ProviderProfile.OpenAi, ProviderProfile.GapGpt, ProviderProfile.OpenAiCompatible })
        {
            var actual = () => protocol.Read(RequestOf(profile, path, minimalBody, headers: headers));

            actual.Should().Throw<ProtocolRejection>().WithMessage("You didn't provide an API key.*").Which.Status.Should().Be(401);
        }
    }

    [Fact]
    public void Read_Should_AcceptARequestWithoutAKey_When_TheProviderIsALocalServer()
    {
        var actual = protocol.Read(RequestOf(ProviderProfile.Local, path, minimalBody));

        actual.Messages.Should().ContainSingle();
    }

    [Theory]
    [InlineData("/v1/chat/completions/", "POST", 404, "The path '/v1/chat/completions/' is not a path of this API.")]
    [InlineData("/v1/completions", "POST", 404, "The path '/v1/completions' is not a path of this API.")]
    [InlineData("/chat/completions", "POST", 404, "The path '/chat/completions' is not a path of this API.")]
    [InlineData("/v1/chat/completions", "GET", 405, "The method GET is not allowed on the path '/v1/chat/completions'.")]
    public void Read_Should_RejectAnotherPathAndAnotherMethod(string requestPath, string method, int status, string expected)
    {
        var actual = () => protocol.Read(RequestOf(ProviderProfile.OpenAi, requestPath, minimalBody, method, key));

        actual.Should().Throw<ProtocolRejection>().WithMessage(expected).Which.Status.Should().Be(status);
    }

    [Theory]
    [InlineData("not json", "The body of the request is not JSON.")]
    [InlineData("""{ "messages": [{ "role": "user", "content": "Hi" }] }""", "The field 'model' is required.")]
    [InlineData("""{ "model": "", "messages": [{ "role": "user", "content": "Hi" }] }""", "The field 'model' must not be empty.")]
    [InlineData("""{ "model": "m" }""", "The field 'messages' must be a list that is not empty.")]
    [InlineData("""{ "model": "m", "messages": [] }""", "The field 'messages' must be a list that is not empty.")]
    [InlineData("""{ "model": "m", "messages": ["Hi"] }""", "The field 'messages[0]' must be a JSON object.")]
    [InlineData("""{ "model": "m", "messages": [{ "content": "Hi" }] }""", "The field 'role' is required.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user" }] }""", "The field 'content' is required.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": [{ "type": "text", "text": "Hi" }] }] }""", "The field 'content' must be a string. The simulator reads text only.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }, { "role": "function", "content": "1" }] }""", "The role 'function' of 'messages[1]' is not one of 'system', 'developer', 'user', 'assistant' and 'tool'. The simulator reads text only.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "tool", "content": "1" }] }""", "The field 'tool_call_id' is required.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "assistant", "content": null, "tool_calls": [{ "id": "c" }] }] }""", "The field 'messages[0].tool_calls[0].function' is required.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "assistant", "tool_calls": [1] }] }""", "The field 'messages[0].tool_calls[0]' must be a JSON object.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "assistant", "tool_calls": [{ "id": "c", "function": { "name": "f" } }] }] }""", "The field 'arguments' is required.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "assistant", "tool_calls": {} }] }""", "The field 'tool_calls' must be a list.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "tools": [1] }""", "Every item of the field 'tools' must be a JSON object.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "tools": [{ "type": "function", "function": {} }] }""", "Every tool of the field 'tools' needs a name.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "temperature": 2.5 }""", "The field 'temperature' must be a number from 0 to 2.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "max_tokens": 0 }""", "The field 'max_tokens' must be a whole number greater than zero.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "max_completion_tokens": "many" }""", "The field 'max_completion_tokens' must be a whole number greater than zero.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "stream": "yes" }""", "The field 'stream' must be true or false.")]
    [InlineData("""{ "model": "m", "messages": [{ "role": "user", "content": "Hi" }], "stream_options": true }""", "The field 'stream_options' must be a JSON object.")]
    public void Read_Should_RejectABodyWithAnotherForm(string body, string expected)
    {
        var actual = () => protocol.Read(RequestOf(ProviderProfile.OpenAi, path, body, headers: key));

        actual.Should().Throw<ProtocolRejection>().WithMessage(expected).Which.Status.Should().Be(400);
    }

    [Fact]
    public void Complete_Should_WriteAChatCompletion()
    {
        var actual = JsonElement.Parse(protocol.Complete(call, Answered));

        actual.GetProperty("id").GetString().Should().Be("chatcmpl-sim-7");
        actual.GetProperty("object").GetString().Should().Be("chat.completion");
        actual.GetProperty("created").GetInt64().Should().Be(1_796_840_000);
        actual.GetProperty("model").GetString().Should().Be("gpt-4o");

        var choice = actual.GetProperty("choices").EnumerateArray().Should().ContainSingle().Subject;

        choice.GetProperty("index").GetInt32().Should().Be(0);
        choice.GetProperty("message").GetProperty("role").GetString().Should().Be("assistant");
        choice.GetProperty("message").GetProperty("content").GetString().Should().Be("Hello, world!");
        choice.GetProperty("message").GetProperty("refusal").ValueKind.Should().Be(JsonValueKind.Null);
        choice.GetProperty("logprobs").ValueKind.Should().Be(JsonValueKind.Null);
        choice.GetProperty("finish_reason").GetString().Should().Be("stop");
        actual.GetProperty("usage").GetRawText().Should().Be("""{"prompt_tokens":12,"completion_tokens":4,"total_tokens":16}""");
    }

    [Theory]
    [InlineData(AnswerFinish.Stop, "stop")]
    [InlineData(AnswerFinish.Length, "length")]
    [InlineData(AnswerFinish.Filter, "content_filter")]
    public void Complete_Should_NameTheReasonOfTheEnd(AnswerFinish finish, string expected)
    {
        var actual = JsonElement.Parse(protocol.Complete(call, Answered with { Finish = finish }));

        actual.GetProperty("choices")[0].GetProperty("finish_reason").GetString().Should().Be(expected);
    }

    [Fact]
    public void Complete_Should_WriteTheCharactersOfEveryLanguageAsTheyAre()
    {
        const string text = "\u0633\u0644\u0627\u0645 <b> \"quoted\" & done";

        var actual = protocol.Complete(call, Answered with { Text = text });

        actual.Should().Contain("\u0633\u0644\u0627\u0645 <b> \\\"quoted\\\" & done");
        JsonElement.Parse(actual).GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString().Should().Be(text);
    }

    [Fact]
    public void Stream_Should_SendTheRole_TheText_TheReasonOfTheEnd_AndTheEndMarker()
    {
        string[] frames =
        [
            .. protocol.StreamStart(call, Answered),
            protocol.StreamPiece(call, Answered, "Hello, "),
            protocol.StreamPiece(call, Answered, "world!"),
            .. protocol.StreamEnd(call, Answered),
        ];

        frames.Should().HaveCount(5).And.AllSatisfy(frame => frame.Should().StartWith("data: ").And.EndWith("\n\n"));
        frames[^1].Should().Be("data: [DONE]\n\n");

        var chunks = DataOf(frames);

        chunks.Should().HaveCount(4).And.AllSatisfy(chunk =>
        {
            chunk.GetProperty("id").GetString().Should().Be("chatcmpl-sim-7");
            chunk.GetProperty("object").GetString().Should().Be("chat.completion.chunk");
            chunk.GetProperty("model").GetString().Should().Be("gpt-4o");
            chunk.GetProperty("choices").GetArrayLength().Should().Be(1);
            chunk.TryGetProperty("usage", out _).Should().BeFalse();
        });
        chunks[0].GetProperty("choices")[0].GetProperty("delta").GetRawText().Should().Be("""{"role":"assistant","content":""}""");
        chunks[1].GetProperty("choices")[0].GetProperty("delta").GetRawText().Should().Be("""{"content":"Hello, "}""");
        chunks[2].GetProperty("choices")[0].GetProperty("delta").GetProperty("content").GetString().Should().Be("world!");
        chunks.Take(3).Should().AllSatisfy(chunk => chunk.GetProperty("choices")[0].GetProperty("finish_reason").ValueKind.Should().Be(JsonValueKind.Null));
        chunks[3].GetProperty("choices")[0].GetProperty("delta").GetRawText().Should().Be("{}");
        chunks[3].GetProperty("choices")[0].GetProperty("finish_reason").GetString().Should().Be("stop");
    }

    [Fact]
    public void Stream_Should_SendTheUsageInAChunkOfItsOwn_When_TheRequestAsksForIt()
    {
        var asked = call with { UsageInStream = true };

        var chunks = DataOf(protocol.StreamEnd(asked, Answered with { Finish = AnswerFinish.Length }));

        chunks.Should().HaveCount(2);
        chunks[0].GetProperty("choices")[0].GetProperty("finish_reason").GetString().Should().Be("length");
        chunks[1].GetProperty("choices").GetArrayLength().Should().Be(0);
        chunks[1].GetProperty("usage").GetRawText().Should().Be("""{"prompt_tokens":12,"completion_tokens":4,"total_tokens":16}""");
        protocol.StreamEnd(asked, Answered).Last().Should().Be("data: [DONE]\n\n");
    }

    [Theory]
    [InlineData(400, "invalid_request_error", null)]
    [InlineData(401, "invalid_request_error", null)]
    [InlineData(404, "invalid_request_error", null)]
    [InlineData(429, "requests", "rate_limit_exceeded")]
    [InlineData(500, "server_error", null)]
    [InlineData(503, "server_error", null)]
    public void Error_Should_WriteTheErrorOfTheApi(int status, string type, string? code)
    {
        var actual = protocol.Error(status, "It failed.", retryAfterSeconds: 3);

        actual.Status.Should().Be(status);
        actual.RetryAfterSeconds.Should().Be(3);

        var error = JsonElement.Parse(actual.Body).GetProperty("error");

        error.GetProperty("message").GetString().Should().Be("It failed.");
        error.GetProperty("type").GetString().Should().Be(type);
        error.GetProperty("param").ValueKind.Should().Be(JsonValueKind.Null);
        error.GetProperty("code").GetString().Should().Be(code);
        protocol.Error(status, "It failed.").RetryAfterSeconds.Should().BeNull();
    }

    [Fact]
    public void TooLong_Should_WriteTheRefusalOfARequestThatExceedsTheContext()
    {
        var actual = protocol.TooLong(promptTokens: 9000, limit: 8192);

        actual.Status.Should().Be(400);
        actual.RetryAfterSeconds.Should().BeNull();

        var error = JsonElement.Parse(actual.Body).GetProperty("error");

        error.GetProperty("message").GetString().Should().Be(
            "This model's maximum context length is 8192 tokens. However, your messages resulted in 9000 tokens. Please reduce the length of the messages.");
        error.GetProperty("type").GetString().Should().Be("invalid_request_error");
        error.GetProperty("param").GetString().Should().Be("messages");
        error.GetProperty("code").GetString().Should().Be("context_length_exceeded");
    }
}
