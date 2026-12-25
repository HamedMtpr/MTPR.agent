using System.Text.Json.Nodes;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

public sealed class SettingsJsonTests : UnitTest
{
    private const string priced = """
        {
          "pricing": {
            "currency": "EUR",
            "models": {
              "deepseek-*": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 },
              "deepseek-v4*": { "inputPerMillionTokens": 3, "outputPerMillionTokens": 4 },
              "DeepSeek-V4.1-Flash": { "inputPerMillionTokens": 0.14, "outputPerMillionTokens": 0.55 },
              "half": { "inputPerMillionTokens": 1 },
              "other-half": { "outputPerMillionTokens": 1 },
              "text": "free"
            }
          }
        }
        """;

    [Fact]
    public void Settings_Should_BeReadWhereTheyStand()
    {
        var settings = of("""{ "model": "scripted", "maxIterations": 5, "limits": { "maxCost": 0.50, "maxToolCalls": "ten" }, "huge": 1e400 }""");

        SettingsJson.TextOf(settings, "model").Should().Be("scripted");
        SettingsJson.TextOf(settings, "maxIterations").Should().BeNull();
        SettingsJson.TextOf(settings, "permissions", "mode").Should().BeNull();
        SettingsJson.TextOf(settings, "model", "name").Should().BeNull();
        SettingsJson.TextOf(null, "model").Should().BeNull();
        SettingsJson.NumberOf(settings, "limits", "maxCost").Should().Be(0.5m);
        SettingsJson.NumberOf(settings, "limits", "maxToolCalls").Should().BeNull();
        SettingsJson.NumberOf(settings, "limits", "maxModelCalls").Should().BeNull();

        // A number that nobody can count with is as good as none.
        SettingsJson.NumberOf(settings, "huge").Should().BeNull();
    }

    [Fact]
    public void Change_Should_SetAndRemoveASetting_AndLeaveTheOthersAsTheyAre()
    {
        var settings = of("""{ "model": "scripted", "limits": "none" }""");

        SettingsJson.Change(settings, 20, "limits", "maxToolCalls");
        SettingsJson.Change(settings, 0.5m, "limits", "maxCost");
        SettingsJson.Change(settings, "automatic", "permissions", "mode");

        settings.ToJsonString().Should().Be("""{"model":"scripted","limits":{"maxToolCalls":20,"maxCost":0.5},"permissions":{"mode":"automatic"}}""");

        SettingsJson.Change(settings, null, "limits", "maxToolCalls");
        SettingsJson.Change(settings, null, "permissions", "mode");
        SettingsJson.Change(settings, null, "pricing", "models", "scripted");

        // Nothing is left of a section whose last setting is removed.
        settings.ToJsonString().Should().Be("""{"model":"scripted","limits":{"maxCost":0.5}}""");
    }

    [Theory]
    [InlineData("deepseek-v4.1-flash", "0.14", "0.55")]
    [InlineData("deepseek-v4.1-pro", "3", "4")]
    [InlineData("deepseek-v3", "1", "2")]
    [InlineData("half", null, null)]
    [InlineData("other-half", null, null)]
    [InlineData("text", null, null)]
    [InlineData("scripted", null, null)]
    public void PriceOf_Should_FindThePriceAsTheAgentDoes(string model, string? input, string? output)
    {
        var price = SettingsJson.PriceOf(of(priced), model);

        (price is null ? null : NumberText.Of(price.Value.Input), price is null ? null : NumberText.Of(price.Value.Output)).Should().Be((input, output));
    }

    [Fact]
    public void Prices_Should_BeUnknown_WhenTheSettingsHaveNone()
    {
        SettingsJson.PriceOf(of("{}"), "scripted").Should().BeNull();
        SettingsJson.PriceOf(null, "scripted").Should().BeNull();
        SettingsJson.CurrencyOf(of("{}")).Should().Be("USD");
        SettingsJson.CurrencyOf(of(priced)).Should().Be("EUR");
    }

    [Fact]
    public void ChangePrice_Should_ReplaceThePriceOfTheSameModel_HoweverItsNameIsWritten()
    {
        var settings = of("""{ "pricing": { "models": { "Scripted": { "inputPerMillionTokens": 1 }, "SCRIPTED": {}, "script*": {} } } }""");

        SettingsJson.ChangePrice(settings, "scripted", (0.14m, 0.55m));

        settings.ToJsonString().Should().Be(
            """{"pricing":{"models":{"script*":{},"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""");

        SettingsJson.ChangePrice(settings, "Scripted", price: null);

        settings.ToJsonString().Should().Be("""{"pricing":{"models":{"script*":{}}}}""");

        var empty = of("{}");

        SettingsJson.ChangePrice(empty, "scripted", price: null);

        empty.Should().BeEmpty();
    }

    private static JsonObject of(string json) => JsonNode.Parse(json)!.AsObject();
}
