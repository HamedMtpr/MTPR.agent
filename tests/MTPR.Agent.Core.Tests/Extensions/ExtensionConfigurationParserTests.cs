using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionConfigurationParserTests : UnitTest
{
    private readonly ExtensionConfigurationParser parser = new(new JsonSchemaValidator());

    [Fact]
    public void Parse_Should_ReadEnabledFlagAndSettingsOfEachExtension()
    {
        var actual = parser.Parse(
            """
            {
              "extensions": {
                "sample": { "enabled": false, "settings": { "greeting": "Hello" } },
                "mtpr": { "enabled": true }
              }
            }
            """);

        actual.Keys.Should().BeEquivalentTo("sample", "mtpr");
        actual["sample"].Enabled.Should().BeFalse();
        actual["sample"].Settings.GetProperty("greeting").GetString().Should().Be("Hello");
        actual["mtpr"].Enabled.Should().BeTrue();
    }

    [Fact]
    public void Parse_Should_EnableExtensionWithoutSettings_When_EntryIsEmpty()
    {
        var actual = parser.Parse("""{ "extensions": { "sample": {} } }""");

        actual["sample"].Enabled.Should().BeTrue();
        actual["sample"].Settings.ValueKind.Should().Be(JsonValueKind.Object);
        actual["sample"].Settings.EnumerateObject().Should().BeEmpty();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "extensions": {} }""")]
    public void Parse_Should_ReturnNothing_When_NoExtensionIsConfigured(string json)
    {
        var actual = parser.Parse(json);

        actual.Should().BeEmpty();
    }

    [Fact]
    public void Parse_Should_Reject_When_TextIsNotJson()
    {
        var act = () => parser.Parse("extensions:");

        act.Should().Throw<ExtensionException>()
            .WithMessage("The extension configuration is not valid JSON:*")
            .WithInnerException<JsonException>();
    }

    [Fact]
    public void Parse_Should_Reject_When_ExtensionIsRepeated()
    {
        var act = () => parser.Parse("""{ "extensions": { "sample": {}, "sample": {} } }""");

        act.Should().Throw<ExtensionException>().WithMessage("The extension configuration is not valid JSON:*");
    }

    [Theory]
    [InlineData("[]", "$: expected type object.")]
    [InlineData("""{ "plugins": {} }""", "$.plugins: no value is allowed here.")]
    [InlineData("""{ "extensions": [] }""", "$.extensions: expected type object.")]
    [InlineData("""{ "extensions": { "sample": true } }""", "$.extensions.sample: expected type object.")]
    [InlineData("""{ "extensions": { "sample": { "enabled": "yes" } } }""", "$.extensions.sample.enabled: expected type boolean.")]
    [InlineData("""{ "extensions": { "sample": { "settings": [] } } }""", "$.extensions.sample.settings: expected type object.")]
    [InlineData("""{ "extensions": { "sample": { "setting": {} } } }""", "$.extensions.sample.setting: no value is allowed here.")]
    public void Parse_Should_Reject_When_StructureIsInvalid(string json, string expected)
    {
        var act = () => parser.Parse(json);

        act.Should().Throw<ExtensionException>().WithMessage($"The extension configuration is invalid: {expected}");
    }

    [Fact]
    public void Parse_Should_Throw_When_TextIsNull()
    {
        var act = () => parser.Parse(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
