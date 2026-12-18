using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Protocols;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

public sealed class RequestJsonTests : UnitTest
{
    private static readonly JsonElement body = JsonElement.Parse(
        """
        {
          "text": "value", "empty": "", "nothing": null, "number": 1.5, "whole": 3, "zero": 0, "huge": 3000000000,
          "yes": true, "no": false, "list": [1, 2], "none": [], "section": { "inner": "x" }
        }
        """);

    [Fact]
    public void Body_Should_ReadAJsonObject()
    {
        RequestJson.Body("""{ "a": 1 }""").GetProperty("a").GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData("", "The body of the request is not JSON.")]
    [InlineData("{ broken", "The body of the request is not JSON.")]
    [InlineData("[1, 2]", "The body of the request must be a JSON object.")]
    [InlineData("\"text\"", "The body of the request must be a JSON object.")]
    public void Body_Should_RejectWhatIsNoJsonObject(string text, string expected)
    {
        rejected(() => RequestJson.Body(text)).Should().Be(expected);
    }

    [Fact]
    public void Text_Should_ReadARequiredTextThatIsNotEmpty()
    {
        RequestJson.Text(body, "text").Should().Be("value");
        rejected(() => RequestJson.Text(body, "empty")).Should().Be("The field 'empty' must not be empty.");
        rejected(() => RequestJson.Text(body, "missing")).Should().Be("The field 'missing' is required.");
        rejected(() => RequestJson.Text(body, "nothing")).Should().Be("The field 'nothing' is required.");
        rejected(() => RequestJson.Text(body, "number")).Should().Be("The field 'number' must be a string. The simulator reads text only.");
    }

    [Fact]
    public void Content_Should_ReadARequiredTextThatCanBeEmpty()
    {
        RequestJson.Content(body, "empty").Should().BeEmpty();
        RequestJson.Content(body, "text").Should().Be("value");
        rejected(() => RequestJson.Content(body, "missing")).Should().Be("The field 'missing' is required.");
        rejected(() => RequestJson.Content(body, "list")).Should().Be("The field 'list' must be a string. The simulator reads text only.");
    }

    [Fact]
    public void OptionalContent_Should_ReadATextThatCanBeMissing()
    {
        RequestJson.OptionalContent(body, "text").Should().Be("value");
        RequestJson.OptionalContent(body, "missing").Should().BeNull();
        RequestJson.OptionalContent(body, "nothing").Should().BeNull();
        rejected(() => RequestJson.OptionalContent(body, "yes")).Should().Be("The field 'yes' must be a string. The simulator reads text only.");
    }

    [Fact]
    public void Items_Should_ReadARequiredListThatIsNotEmpty()
    {
        RequestJson.Items(body, "list").Select(item => item.GetInt32()).Should().Equal(1, 2);

        foreach (var name in new[] { "none", "missing", "nothing", "text" })
        {
            rejected(() => RequestJson.Items(body, name)).Should().Be($"The field '{name}' must be a list that is not empty.");
        }
    }

    [Fact]
    public void Object_Should_AcceptAnObjectOnly()
    {
        RequestJson.Object(body, "The body").ValueKind.Should().Be(JsonValueKind.Object);
        rejected(() => RequestJson.Object(body.GetProperty("list"), "The field 'list'")).Should().Be("The field 'list' must be a JSON object.");
    }

    [Fact]
    public void Section_Should_ReadAnOptionalObject()
    {
        RequestJson.Section(body, "section").GetProperty("inner").GetString().Should().Be("x");
        RequestJson.Section(body, "missing").EnumerateObject().Should().BeEmpty();
        RequestJson.Section(body, "nothing").EnumerateObject().Should().BeEmpty();
        RequestJson.OptionalSection(body, "section").Should().NotBeNull();
        RequestJson.OptionalSection(body, "missing").Should().BeNull();
        rejected(() => RequestJson.Section(body, "text")).Should().Be("The field 'text' must be a JSON object.");
    }

    [Fact]
    public void Number_Should_ReadAnOptionalNumberInsideItsRange()
    {
        RequestJson.Number(body, "number", 0, 2).Should().Be(1.5);
        RequestJson.Number(body, "number", 1.5, 1.5).Should().Be(1.5);
        RequestJson.Number(body, "missing", 0, 2).Should().BeNull();
        RequestJson.Number(body, "nothing", 0, 2).Should().BeNull();
        rejected(() => RequestJson.Number(body, "number", 0, 1)).Should().Be("The field 'number' must be a number from 0 to 1.");
        rejected(() => RequestJson.Number(body, "number", 1.75, 2)).Should().Be("The field 'number' must be a number from 1.75 to 2.");
        rejected(() => RequestJson.Number(body, "text", 0, 2)).Should().Be("The field 'text' must be a number from 0 to 2.");
    }

    [Fact]
    public void Positive_Should_ReadAnOptionalWholeNumberGreaterThanZero()
    {
        RequestJson.Positive(body, "whole").Should().Be(3);
        RequestJson.Positive(body, "missing").Should().BeNull();
        RequestJson.Positive(body, "nothing").Should().BeNull();

        foreach (var name in new[] { "zero", "number", "huge", "text" })
        {
            rejected(() => RequestJson.Positive(body, name)).Should().Be($"The field '{name}' must be a whole number greater than zero.");
        }
    }

    [Fact]
    public void OptionalList_Should_ReadAListThatCanBeMissingOrEmpty()
    {
        RequestJson.OptionalList(body, "list")!.Select(item => item.GetInt32()).Should().Equal(1, 2);
        RequestJson.OptionalList(body, "none").Should().BeNull();
        RequestJson.OptionalList(body, "missing").Should().BeNull();
        RequestJson.OptionalList(body, "nothing").Should().BeNull();
        rejected(() => RequestJson.OptionalList(body, "text")).Should().Be("The field 'text' must be a list.");
    }

    [Fact]
    public void Tools_Should_ReadTheToolsOfARequest_AndRejectToolsThatCannotBeOffered()
    {
        RequestJson.Tools(body).Should().BeEmpty();
        RequestJson.Tools(JsonElement.Parse("""{ "tools": [{ "name": "f", "description": "d", "input_schema": {} }] }""")).Should().Equal(new OfferedTool("f", "d", "{}"));
        rejected(() => RequestJson.Tools(JsonElement.Parse("""{ "tools": ["f"] }"""))).Should().Be("Every item of the field 'tools' must be a JSON object.");
        rejected(() => RequestJson.Tools(JsonElement.Parse("""{ "tools": [{ "description": "d" }] }"""))).Should().Be("Every tool of the field 'tools' needs a name.");
    }

    [Fact]
    public void Flag_Should_ReadAnOptionalValueThatIsTrueOrFalse()
    {
        RequestJson.Flag(body, "yes").Should().BeTrue();
        RequestJson.Flag(body, "no").Should().BeFalse();
        RequestJson.Flag(body, "missing").Should().BeFalse();
        RequestJson.Flag(body, "nothing").Should().BeFalse();
        rejected(() => RequestJson.Flag(body, "text")).Should().Be("The field 'text' must be true or false.");
    }

    [Fact]
    public void Without_Should_KeepTheSettingsOfARequest_AndLeaveOutItsConversation()
    {
        var request = JsonElement.Parse("""{ "model": "m", "messages": [{ "role": "user" }], "temperature": null, "stream": true, "nested": { "a": [1] } }""");

        var actual = RequestJson.Without(request, "model", "messages");

        actual.Should().Be("""{"temperature":null,"stream":true,"nested":{"a":[1]}}""");
        RequestJson.Without(request, "model", "messages", "temperature", "stream", "nested").Should().Be("{}");
    }

    private static string rejected(Action read)
    {
        var rejection = read.Should().Throw<ProtocolRejection>().Which;

        rejection.Status.Should().Be(400);

        return rejection.Message;
    }
}
