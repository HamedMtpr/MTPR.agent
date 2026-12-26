using System.Text.Json.Nodes;
using MTPR.Agent.Core.Configuration;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Configuration;

public sealed class ConfigurationPatchTests : UnitTest
{
    [Theory]
    [InlineData("""{"model":"first"}""", """{"model":"second"}""", """{"model":"second"}""")]
    [InlineData("""{"model":"first"}""", """{"maxIterations":3}""", """{"model":"first","maxIterations":3}""")]
    [InlineData("""{"model":"first","maxIterations":3}""", """{"model":null}""", """{"maxIterations":3}""")]
    [InlineData("""{"model":"first"}""", """{"maxIterations":null}""", """{"model":"first"}""")]
    [InlineData("""{"model":"first"}""", "{}", """{"model":"first"}""")]
    public void Apply_Should_ChangeOnlyTheSettingsThatTheChangesName(string settings, string changes, string expected) =>
        apply(settings, changes).Should().Be(expected);

    [Theory]
    [InlineData("""{"limits":{"maxCost":0.5}}""", """{"limits":{"maxToolCalls":7}}""", """{"limits":{"maxCost":0.5,"maxToolCalls":7}}""")]
    [InlineData("""{"limits":{"maxCost":0.5,"maxToolCalls":7}}""", """{"limits":{"maxCost":1}}""", """{"limits":{"maxCost":1,"maxToolCalls":7}}""")]
    [InlineData("""{"limits":{"maxCost":0.5,"maxToolCalls":7}}""", """{"limits":{"maxCost":null}}""", """{"limits":{"maxToolCalls":7}}""")]
    [InlineData("{}", """{"pricing":{"models":{"a*":{"inputPerMillionTokens":1}}}}""", """{"pricing":{"models":{"a*":{"inputPerMillionTokens":1}}}}""")]
    [InlineData("""{"model":"first"}""", """{"model":{"name":"second"}}""", """{"model":{"name":"second"}}""")]
    public void Apply_Should_ChangeASectionSettingBySetting(string settings, string changes, string expected) =>
        apply(settings, changes).Should().Be(expected);

    [Theory]
    [InlineData("""{"permissions":{"mode":"default"},"limits":{"maxCost":0.5}}""", """{"limits":{"maxCost":null}}""", """{"permissions":{"mode":"default"}}""")]
    [InlineData("""{"permissions":{"mode":"default"},"limits":{"maxCost":0.5}}""", """{"limits":null}""", """{"permissions":{"mode":"default"}}""")]
    [InlineData("""{"pricing":{"models":{"first":{"inputPerMillionTokens":1}}}}""", """{"pricing":{"models":{"first":null}}}""", "{}")]
    [InlineData("{}", """{"limits":{"maxCost":null}}""", "{}")]
    public void Apply_Should_LeaveNothingOfASectionWithoutSettings(string settings, string changes, string expected) =>
        apply(settings, changes).Should().Be(expected);

    [Fact]
    public void Apply_Should_ReplaceAListAsAWhole() =>
        apply(
            """{"permissions":{"mode":"default","rules":[{"tool":"read_file","decision":"ask"},{"tool":"write_file","decision":"deny"}]}}""",
            """{"permissions":{"rules":[]}}""").Should().Be("""{"permissions":{"mode":"default","rules":[]}}""");

    [Fact]
    public void Apply_Should_TouchNeitherTheSettingsNorTheChanges()
    {
        var settings = parse("""{"limits":{"maxCost":0.5}}""");
        var changes = parse("""{"limits":{"maxToolCalls":7},"model":"first"}""");
        var changed = ConfigurationPatch.Apply(settings, changes);

        changed["limits"]!["maxCost"] = 1;
        changed["limits"]!["maxToolCalls"] = 1;
        changed["model"] = "second";

        settings.ToJsonString().Should().Be("""{"limits":{"maxCost":0.5}}""");
        changes.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":7},"model":"first"}""");
    }

    [Fact]
    public void Apply_Should_NeedSettingsAndChanges()
    {
        var withoutSettings = () => ConfigurationPatch.Apply(null!, []);
        var withoutChanges = () => ConfigurationPatch.Apply([], null!);

        withoutSettings.Should().Throw<ArgumentNullException>().WithParameterName("settings");
        withoutChanges.Should().Throw<ArgumentNullException>().WithParameterName("changes");
    }

    private static string apply(string settings, string changes) => ConfigurationPatch.Apply(parse(settings), parse(changes)).ToJsonString();

    private static JsonObject parse(string json) => JsonNode.Parse(json)!.AsObject();
}
