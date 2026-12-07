using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionManifestParserTests : UnitTest
{
    private const string completeManifest = """
        {
          "id": "sample",
          "name": "Sample extension",
          "version": "1.2.3",
          "description": "Adds sample tools.",
          "apiVersion": 1,
          "assembly": "Sample.Extension.dll",
          "entryType": "Sample.SampleExtension",
          "configurationSchema": { "type": "object", "required": ["greeting"] }
        }
        """;

    private readonly ExtensionManifestParser parser = new(new JsonSchemaValidator());

    [Fact]
    public void Parse_Should_ReadEveryProperty()
    {
        var actual = parser.Parse(completeManifest);

        actual.Id.Should().Be("sample");
        actual.Name.Should().Be("Sample extension");
        actual.Version.Should().Be("1.2.3");
        actual.Description.Should().Be("Adds sample tools.");
        actual.ApiVersion.Should().Be(ExtensionManifest.CurrentApiVersion);
        actual.Assembly.Should().Be("Sample.Extension.dll");
        actual.EntryType.Should().Be("Sample.SampleExtension");
        actual.ConfigurationSchema!.Value.GetProperty("required")[0].GetString().Should().Be("greeting");
    }

    [Fact]
    public void Parse_Should_UseDefaults_When_OptionalPropertiesAreMissing()
    {
        var actual = parser.Parse(change(manifest =>
        {
            manifest.Remove("description");
            manifest.Remove("configurationSchema");
        }));

        actual.Description.Should().BeEmpty();
        actual.ConfigurationSchema.Should().BeNull();
    }

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("10.20.30")]
    [InlineData("1.0.0-beta.1")]
    [InlineData("1.0.0+build.5")]
    [InlineData("1.0.0-rc.1+build-5.sha")]
    public void Parse_Should_AcceptSemanticVersion(string version)
    {
        var actual = parser.Parse(change(manifest => manifest["version"] = version));

        actual.Version.Should().Be(version);
    }

    [Fact]
    public void Parse_Should_Reject_When_TextIsNotJson()
    {
        var act = () => parser.Parse("{ not json");

        act.Should().Throw<ExtensionException>().WithMessage("The manifest is not valid JSON:*").WithInnerException<JsonException>();
    }

    [Fact]
    public void Parse_Should_Reject_When_PropertyIsRepeated()
    {
        var act = () => parser.Parse("""{ "id": "first", "id": "second" }""");

        act.Should().Throw<ExtensionException>().WithMessage("The manifest is not valid JSON:*");
    }

    [Fact]
    public void Parse_Should_Reject_When_ManifestIsNotAnObject()
    {
        var act = () => parser.Parse("[]");

        act.Should().Throw<ExtensionException>().WithMessage("The manifest is invalid: $: expected type object.");
    }

    [Theory]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("version")]
    [InlineData("apiVersion")]
    [InlineData("assembly")]
    [InlineData("entryType")]
    public void Parse_Should_Reject_When_RequiredPropertyIsMissing(string property)
    {
        var act = () => parser.Parse(change(manifest => manifest.Remove(property)));

        act.Should().Throw<ExtensionException>().WithMessage($"The manifest is invalid:*required property '{property}' is missing.*");
    }

    [Fact]
    public void Parse_Should_Reject_When_PropertyIsUnknown()
    {
        var act = () => parser.Parse(change(manifest => manifest["entrytype"] = "Sample.SampleExtension"));

        act.Should().Throw<ExtensionException>().WithMessage("The manifest is invalid: $.entrytype: no value is allowed here.");
    }

    [Theory]
    [InlineData("id", "5", "$.id: expected type string.")]
    [InlineData("apiVersion", "\"1\"", "$.apiVersion: expected type integer.")]
    [InlineData("apiVersion", "1.5", "$.apiVersion: expected type integer.")]
    [InlineData("configurationSchema", "true", "$.configurationSchema: expected type object.")]
    public void Parse_Should_Reject_When_PropertyHasWrongType(string property, string json, string expected)
    {
        var act = () => parser.Parse(change(manifest => manifest[property] = JsonNode.Parse(json)));

        act.Should().Throw<ExtensionException>().WithMessage($"The manifest is invalid: {expected}");
    }

    [Theory]
    [InlineData("id", "\"Sample\"", "$.id: must be lower-case words")]
    [InlineData("id", "\"sample__tools\"", "$.id: must be lower-case words")]
    [InlineData("name", "\" \"", "$.name: must not be empty.")]
    [InlineData("version", "\"1.0\"", "$.version: must be a semantic version such as 1.0.0.")]
    [InlineData("version", "\"v1.0.0\"", "$.version: must be a semantic version such as 1.0.0.")]
    [InlineData("version", "\"01.0.0\"", "$.version: must be a semantic version such as 1.0.0.")]
    [InlineData("version", "\"1.0.0-\"", "$.version: must be a semantic version such as 1.0.0.")]
    [InlineData("version", "\"1.0.0\\n\"", "$.version: must be a semantic version such as 1.0.0.")]
    [InlineData("apiVersion", "2", "$.apiVersion: version 2 is not supported; this host supports version 1.")]
    [InlineData("apiVersion", "0", "$.apiVersion: version 0 is not supported; this host supports version 1.")]
    [InlineData("apiVersion", "1.0", "$.apiVersion: version 1.0 is not supported; this host supports version 1.")]
    [InlineData("apiVersion", "99999999999", "$.apiVersion: version 99999999999 is not supported; this host supports version 1.")]
    [InlineData("assembly", "\"\"", "$.assembly: must not be empty.")]
    [InlineData("entryType", "\"  \"", "$.entryType: must not be empty.")]
    public void Parse_Should_Reject_When_ValueIsNotAllowed(string property, string json, string expected)
    {
        var act = () => parser.Parse(change(manifest => manifest[property] = JsonNode.Parse(json)));

        act.Should().Throw<ExtensionException>().WithMessage($"The manifest is invalid: {expected}*");
    }

    [Fact]
    public void Parse_Should_ReportEveryProblemAtOnce()
    {
        var act = () => parser.Parse(change(manifest =>
        {
            manifest["id"] = "Bad Id";
            manifest["version"] = "one";
            manifest["assembly"] = "";
        }));

        act.Should().Throw<ExtensionException>()
            .WithMessage("*$.id:*")
            .WithMessage("*$.version:*")
            .WithMessage("*$.assembly:*");
    }

    [Fact]
    public void Parse_Should_Throw_When_TextIsNull()
    {
        var act = () => parser.Parse(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    private static string change(Action<JsonObject> edit)
    {
        var manifest = JsonNode.Parse(completeManifest)!.AsObject();

        edit(manifest);

        return manifest.ToJsonString();
    }
}
