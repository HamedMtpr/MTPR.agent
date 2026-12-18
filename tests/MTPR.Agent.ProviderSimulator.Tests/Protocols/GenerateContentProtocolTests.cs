using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

public sealed class GenerateContentProtocolTests : ProtocolTest
{
    private const string completePath = "/v1beta/models/gemini-2.5-flash:generateContent";
    private const string streamPath = "/v1beta/models/gemini-2.5-flash:streamGenerateContent";
    private const string minimalBody = """{ "contents": [{ "role": "user", "parts": [{ "text": "Hi" }] }], "generationConfig": { "temperature": null, "maxOutputTokens": null } }""";

    private static readonly (string Name, string Value)[] key = [("x-goog-api-key", "AIza-test")];
    private static readonly (string Name, string Value)[] events = [("alt", "sse")];
    private static readonly GenerateContentProtocol protocol = new();
    private static readonly ProviderCall call = new("gemini-2.5-flash", [new(ConversationMessage.User, "Hi")], Streamed: true, MaxOutputTokens: null, Parameters: "{}");

    [Fact]
    public void Root_Should_BeTheVersionOfTheApi()
    {
        protocol.Root.Should().Be("v1beta/");
    }

    [Fact]
    public void Read_Should_TakeTheModelFromThePath_AndPutTheInstructionsInFrontOfTheConversation()
    {
        const string body =
            """
            {
              "systemInstruction": { "parts": [{ "text": "Be brief." }, { "text": " Be kind." }] },
              "contents": [
                { "role": "user", "parts": [{ "text": "Hi" }] },
                { "role": "model", "parts": [{ "text": "Hel" }, { "text": "lo" }] },
                { "parts": [{ "text": "" }] }
              ],
              "generationConfig": { "temperature": 2, "maxOutputTokens": 64 },
              "safetySettings": []
            }
            """;

        var actual = protocol.Read(RequestOf(ProviderProfile.Google, completePath, body, headers: key));

        actual.Model.Should().Be("gemini-2.5-flash");
        actual.Messages.Should().Equal(
            new(ConversationMessage.System, "Be brief. Be kind."),
            new(ConversationMessage.User, "Hi"),
            new(ConversationMessage.Assistant, "Hello"),
            new(ConversationMessage.User, string.Empty));
        actual.Streamed.Should().BeFalse();
        actual.MaxOutputTokens.Should().Be(64);
        actual.Parameters.Should().Be("""{"generationConfig":{"temperature":2,"maxOutputTokens":64},"safetySettings":[]}""");
    }

    [Fact]
    public void Read_Should_ReadTheInstructionsUnderTheirOtherName()
    {
        const string body = """{ "system_instruction": { "parts": [{ "text": "Be brief." }] }, "contents": [{ "parts": [{ "text": "Hi" }] }] }""";

        var actual = protocol.Read(RequestOf(ProviderProfile.Google, completePath, body, headers: key));

        actual.Messages.Should().Equal(new ConversationMessage(ConversationMessage.System, "Be brief."), new ConversationMessage(ConversationMessage.User, "Hi"));
        actual.MaxOutputTokens.Should().BeNull();
        actual.Parameters.Should().Be("{}");
    }

    [Fact]
    public void Read_Should_TellAStreamAsEventsFromAStreamAsAList()
    {
        var asEvents = protocol.Read(RequestOf(ProviderProfile.Google, streamPath, minimalBody, headers: key, query: events));
        var asList = protocol.Read(RequestOf(ProviderProfile.Google, streamPath, minimalBody, headers: key));

        asEvents.Streamed.Should().BeTrue();
        asEvents.StreamedAsEvents.Should().BeTrue();
        asList.Streamed.Should().BeTrue();
        asList.StreamedAsEvents.Should().BeFalse();
        asEvents.Messages.Should().Equal(new ConversationMessage(ConversationMessage.User, "Hi"));
    }

    [Fact]
    public void Read_Should_AcceptTheKeyInTheAddress()
    {
        var actual = protocol.Read(RequestOf(ProviderProfile.Google, completePath, minimalBody, query: [("key", "AIza-test")]));

        actual.Model.Should().Be("gemini-2.5-flash");
    }

    [Fact]
    public void Read_Should_RejectARequestWithoutAKey()
    {
        (string Name, string Value)[][] sent = [[], [("x-goog-api-key", " ")]];

        foreach (var headers in sent)
        {
            var actual = () => protocol.Read(RequestOf(ProviderProfile.Google, completePath, minimalBody, headers: headers, query: [("key", string.Empty)]));

            actual.Should().Throw<ProtocolRejection>().WithMessage("Method doesn't allow unregistered callers*").Which.Status.Should().Be(403);
        }
    }

    [Theory]
    [InlineData("/v1beta/models/gemini-2.5-flash:countTokens", "POST", 404)]
    [InlineData("/v1beta/models/gemini-2.5-flash", "POST", 404)]
    [InlineData("/v1beta/models/:generateContent", "POST", 404)]
    [InlineData("/v1/models/gemini-2.5-flash:generateContent", "POST", 404)]
    [InlineData("/v1beta/models/gemini-2.5-flash:generateContent", "GET", 405)]
    public void Read_Should_RejectAnotherPathAndAnotherMethod(string requestPath, string method, int status)
    {
        var actual = () => protocol.Read(RequestOf(ProviderProfile.Google, requestPath, minimalBody, method, key));

        actual.Should().Throw<ProtocolRejection>().Which.Status.Should().Be(status);
    }

    [Theory]
    [InlineData("{", "The body of the request is not JSON.")]
    [InlineData("{}", "The field 'contents' must be a list that is not empty.")]
    [InlineData("""{ "contents": ["Hi"] }""", "The field 'contents[0]' must be a JSON object.")]
    [InlineData("""{ "contents": [{ "role": "user" }] }""", "The field 'parts' must be a list that is not empty.")]
    [InlineData("""{ "contents": [{ "role": "user", "parts": ["Hi"] }] }""", "The field 'contents[0].parts[0]' must be a JSON object.")]
    [InlineData("""{ "contents": [{ "role": "user", "parts": [{ "inlineData": {} }] }] }""", "The field 'text' is required.")]
    [InlineData("""{ "contents": [{ "role": "assistant", "parts": [{ "text": "Hi" }] }] }""", "The role 'assistant' of 'contents[0]' is not one of 'user' and 'model'.")]
    [InlineData("""{ "contents": [{ "role": 1, "parts": [{ "text": "Hi" }] }] }""", "The field 'role' must be a string. The simulator reads text only.")]
    [InlineData("""{ "systemInstruction": "Be brief.", "contents": [{ "parts": [{ "text": "Hi" }] }] }""", "The field 'systemInstruction' must be a JSON object.")]
    [InlineData("""{ "systemInstruction": {}, "contents": [{ "parts": [{ "text": "Hi" }] }] }""", "The field 'parts' must be a list that is not empty.")]
    [InlineData("""{ "contents": [{ "parts": [{ "text": "Hi" }] }], "generationConfig": 5 }""", "The field 'generationConfig' must be a JSON object.")]
    [InlineData("""{ "contents": [{ "parts": [{ "text": "Hi" }] }], "generationConfig": { "temperature": -1 } }""", "The field 'temperature' must be a number from 0 to 2.")]
    [InlineData("""{ "contents": [{ "parts": [{ "text": "Hi" }] }], "generationConfig": { "maxOutputTokens": 1.5 } }""", "The field 'maxOutputTokens' must be a whole number greater than zero.")]
    public void Read_Should_RejectABodyWithAnotherForm(string body, string expected)
    {
        var actual = () => protocol.Read(RequestOf(ProviderProfile.Google, completePath, body, headers: key));

        actual.Should().Throw<ProtocolRejection>().WithMessage(expected).Which.Status.Should().Be(400);
    }

    [Fact]
    public void Complete_Should_WriteAResponseWithOneCandidate()
    {
        var actual = JsonElement.Parse(protocol.Complete(call, Answered));

        var candidate = actual.GetProperty("candidates").EnumerateArray().Should().ContainSingle().Subject;

        candidate.GetProperty("content").GetRawText().Should().Be("""{"parts":[{"text":"Hello, world!"}],"role":"model"}""");
        candidate.GetProperty("finishReason").GetString().Should().Be("STOP");
        candidate.GetProperty("index").GetInt32().Should().Be(0);
        actual.GetProperty("usageMetadata").GetRawText().Should().Be("""{"promptTokenCount":12,"candidatesTokenCount":4,"totalTokenCount":16}""");
        actual.GetProperty("modelVersion").GetString().Should().Be("gemini-2.5-flash");
        actual.GetProperty("responseId").GetString().Should().Be("sim-7");
    }

    [Theory]
    [InlineData(AnswerFinish.Stop, "STOP")]
    [InlineData(AnswerFinish.Length, "MAX_TOKENS")]
    [InlineData(AnswerFinish.Filter, "SAFETY")]
    public void Complete_Should_NameTheReasonOfTheEnd(AnswerFinish finish, string expected)
    {
        var actual = JsonElement.Parse(protocol.Complete(call, Answered with { Finish = finish }));

        actual.GetProperty("candidates")[0].GetProperty("finishReason").GetString().Should().Be(expected);
    }

    [Fact]
    public void Stream_Should_SendEveryPartAsAResponse_AndTheReasonOfTheEndWithTheLastOne()
    {
        string[] frames =
        [
            .. protocol.StreamStart(call, Answered),
            protocol.StreamPiece(call, Answered, "Hello, "),
            protocol.StreamPiece(call, Answered, "world!"),
            .. protocol.StreamEnd(call, Answered),
        ];

        frames.Should().HaveCount(3).And.AllSatisfy(frame => frame.Should().StartWith("data: ").And.EndWith("\n\n"));

        var responses = DataOf(frames);

        responses.Select(response => response.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString())
            .Should().Equal("Hello, ", "world!", string.Empty);
        responses.Take(2).Should().AllSatisfy(response =>
        {
            response.GetProperty("candidates")[0].TryGetProperty("finishReason", out _).Should().BeFalse();
            response.TryGetProperty("usageMetadata", out _).Should().BeFalse();
            response.GetProperty("responseId").GetString().Should().Be("sim-7");
        });
        responses[2].GetProperty("candidates")[0].GetProperty("finishReason").GetString().Should().Be("STOP");
        responses[2].GetProperty("usageMetadata").GetProperty("totalTokenCount").GetInt32().Should().Be(16);
    }

    [Fact]
    public void Stream_Should_SendAListOfResponses_When_TheRequestDoesNotAskForEvents()
    {
        var asList = call with { StreamedAsEvents = false };
        string[] frames =
        [
            .. protocol.StreamStart(asList, Answered),
            protocol.StreamPiece(asList, Answered, "Hello, "),
            protocol.StreamPiece(asList, Answered, "world!"),
            .. protocol.StreamEnd(asList, Answered),
        ];

        var actual = JsonElement.Parse(string.Concat(frames));

        actual.ValueKind.Should().Be(JsonValueKind.Array);
        actual.EnumerateArray().Select(response => response.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString())
            .Should().Equal("Hello, ", "world!", string.Empty);
        actual[2].GetProperty("candidates")[0].GetProperty("finishReason").GetString().Should().Be("STOP");
    }

    [Theory]
    [InlineData(400, "INVALID_ARGUMENT")]
    [InlineData(403, "PERMISSION_DENIED")]
    [InlineData(404, "NOT_FOUND")]
    [InlineData(429, "RESOURCE_EXHAUSTED")]
    [InlineData(500, "INTERNAL")]
    [InlineData(503, "UNAVAILABLE")]
    [InlineData(504, "DEADLINE_EXCEEDED")]
    [InlineData(418, "UNKNOWN")]
    public void Error_Should_WriteTheErrorOfTheApi(int status, string name)
    {
        var actual = protocol.Error(status, "It failed.");

        actual.Status.Should().Be(status);
        actual.RetryAfterSeconds.Should().BeNull();
        actual.Body.Should().Be($$$"""{"error":{"code":{{{status}}},"message":"It failed.","status":"{{{name}}}"}}""");
    }

    [Fact]
    public void Error_Should_AskForAWaitInTheBody_AndNotInAHeader()
    {
        var actual = protocol.Error(429, "Quota exceeded.", retryAfterSeconds: 34);

        actual.RetryAfterSeconds.Should().BeNull();
        JsonElement.Parse(actual.Body).GetProperty("error").GetProperty("details").GetRawText()
            .Should().Be("""[{"@type":"type.googleapis.com/google.rpc.RetryInfo","retryDelay":"34s"}]""");
    }

    [Fact]
    public void TooLong_Should_WriteTheRefusalOfAnInputThatIsTooLong()
    {
        var actual = protocol.TooLong(promptTokens: 1_200_000, limit: 1_048_576);

        actual.Status.Should().Be(400);

        var error = JsonElement.Parse(actual.Body).GetProperty("error");

        error.GetProperty("status").GetString().Should().Be("INVALID_ARGUMENT");
        error.GetProperty("message").GetString().Should().Be("The input token count (1200000) exceeds the maximum number of tokens allowed (1048576).");
    }
}
