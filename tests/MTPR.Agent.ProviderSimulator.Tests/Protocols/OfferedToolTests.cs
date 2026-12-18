using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Protocols;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

public sealed class OfferedToolTests : UnitTest
{
    [Fact]
    public void From_Should_ReadTheFunctionsOfTheChatCompletionsProtocol()
    {
        var body = JsonElement.Parse("""{ "tools": [{ "type": "function", "function": { "name": "read_file", "description": "Reads.", "parameters": {"type":"object"} } }] }""");

        OfferedTool.From(body).Should().Equal(new OfferedTool("read_file", "Reads.", """{"type":"object"}"""));
    }

    [Fact]
    public void From_Should_ReadTheToolsOfTheMessagesProtocol()
    {
        var body = JsonElement.Parse("""{ "tools": [{ "name": "read_file", "description": "Reads.", "input_schema": {"type":"object"} }] }""");

        OfferedTool.From(body).Should().Equal(new OfferedTool("read_file", "Reads.", """{"type":"object"}"""));
    }

    [Fact]
    public void From_Should_ReadTheFunctionDeclarationsOfTheGenerateContentProtocol_UnderEitherNameOfTheirSchema()
    {
        var body = JsonElement.Parse(
            """
            { "tools": [{ "functionDeclarations": [
              { "name": "a", "description": "A.", "parametersJsonSchema": {"type":"object"} },
              { "name": "b", "description": "B.", "parameters": {"type":"OBJECT"} },
              { "name": "c" },
              7
            ] }] }
            """);

        OfferedTool.From(body).Should().Equal(
            new OfferedTool("a", "A.", """{"type":"object"}"""),
            new OfferedTool("b", "B.", """{"type":"OBJECT"}"""),
            new OfferedTool("c", string.Empty, "{}"));
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{ "tools": null }""")]
    [InlineData("""{ "tools": {} }""")]
    [InlineData("""{ "tools": [1, "x"] }""")]
    [InlineData("""[1]""")]
    public void From_Should_FindNoTool_InARequestThatOffersNone(string json)
    {
        OfferedTool.From(JsonElement.Parse(json)).Should().BeEmpty();
    }

    [Fact]
    public void From_Should_GiveAToolWithoutAName_AnEmptyOne()
    {
        var body = JsonElement.Parse("""{ "tools": [{ "name": 1, "function": 2 }] }""");

        OfferedTool.From(body).Should().Equal(new OfferedTool(string.Empty, string.Empty, "{}"));
    }

    [Fact]
    public void From_Should_FindNoTool_InSettingsThatWereNeverRead()
    {
        OfferedTool.From(default).Should().BeEmpty();
    }
}
