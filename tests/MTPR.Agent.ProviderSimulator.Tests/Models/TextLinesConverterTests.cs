using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Models;

public sealed class TextLinesConverterTests : UnitTest
{
    [Theory]
    [InlineData("one line", """{"role":"user","text":["one line"]}""")]
    [InlineData("first\nsecond\n", """{"role":"user","text":["first","second",""]}""")]
    [InlineData("", """{"role":"user","text":[""]}""")]
    [InlineData("windows\r\nline", """{"role":"user","text":["windows\r","line"]}""")]
    public void Write_Should_WriteATextAsItsLines(string text, string expected)
    {
        var actual = JsonSerializer.Serialize(new ConversationMessage(ConversationMessage.User, text), SimulatorJson.Compact);

        actual.Should().Be(expected);
        JsonSerializer.Deserialize<ConversationMessage>(actual, SimulatorJson.Compact)!.Text.Should().Be(text);
    }

    [Theory]
    [InlineData("""{"role":"user","text":"one string\nwith two lines"}""", "one string\nwith two lines")]
    [InlineData("""{"role":"user","text":[]}""", "")]
    [InlineData("""{"role":"user","text":["a","b"]}""", "a\nb")]
    public void Read_Should_AcceptAStringAndAListOfLines(string json, string expected)
    {
        var actual = JsonSerializer.Deserialize<ConversationMessage>(json, SimulatorJson.Compact);

        actual.Should().Be(new ConversationMessage(ConversationMessage.User, expected));
    }

    [Theory]
    [InlineData("""{"role":"user","text":12}""", "A text is a string or the list of its lines.")]
    [InlineData("""{"role":"user","text":{"lines":[]}}""", "A text is a string or the list of its lines.")]
    [InlineData("""{"role":"user","text":["a",1]}""", "A line of a text is a string.")]
    [InlineData("""{"role":"user","text":["a",["b"]]}""", "A line of a text is a string.")]
    public void Read_Should_RejectAnotherForm(string json, string expected)
    {
        var actual = () => JsonSerializer.Deserialize<ConversationMessage>(json, SimulatorJson.Compact);

        actual.Should().Throw<JsonException>().WithMessage(expected + "*");
    }

    [Theory]
    [InlineData("""{"text":"no role"}""")]
    [InlineData("""{"role":null,"text":"x"}""")]
    [InlineData("""{"role":"user"}""")]
    public void Read_Should_RejectAMessageWithoutARoleOrAText(string json)
    {
        var actual = () => JsonSerializer.Deserialize<ConversationMessage>(json, SimulatorJson.Compact);

        actual.Should().Throw<JsonException>();
    }

    [Fact]
    public void Roles_Should_BeTheRolesOfAConversation_InEitherFormOfTheToolCalls()
    {
        ConversationMessage.Roles.Should().Equal("system", "user", "assistant", "tool");
    }
}
