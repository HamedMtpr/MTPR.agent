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
    public void Change_Should_NameTheSettingsThatChange_AndNoOthers()
    {
        JsonObject changes = [];

        SettingsJson.Change(changes, "scripted", "model");
        SettingsJson.Change(changes, 20, "limits", "maxToolCalls");
        SettingsJson.Change(changes, 0.5m, "limits", "maxCost");

        // A setting that is removed has to be named as well. It has no value then.
        SettingsJson.Change(changes, null, "limits", "maxModelCalls");
        SettingsJson.Change(changes, null, "pricing", "models", "scripted");

        changes.ToJsonString().Should().Be(
            """{"model":"scripted","limits":{"maxToolCalls":20,"maxCost":0.5,"maxModelCalls":null},"pricing":{"models":{"scripted":null}}}""");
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
    public void PriceOf_Should_TakeTheLastPrice_WhenTheNameOfTheModelIsWrittenInTwoWays()
    {
        // A file of the service writes the name in one way, and a change of a client in another one.
        var settings = of("""
            {
              "pricing": {
                "models": {
                  "Scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 },
                  "scripted": { "inputPerMillionTokens": 3, "outputPerMillionTokens": 4 }
                }
              }
            }
            """);

        SettingsJson.PriceOf(settings, "SCRIPTED").Should().Be((3m, 4m));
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
        var known = of("""{ "pricing": { "models": { "Scripted": { "inputPerMillionTokens": 1 }, "SCRIPTED": {}, "script*": {} } } }""");

        changesOf(known, "scripted", (0.14m, 0.55m)).Should().Be(
            """{"pricing":{"models":{"Scripted":null,"SCRIPTED":null,"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""");
        changesOf(known, "SCRIPTED", (0.14m, 0.55m)).Should().Be(
            """{"pricing":{"models":{"Scripted":null,"SCRIPTED":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""");
        changesOf(known, "scripted", price: null).Should().Be("""{"pricing":{"models":{"Scripted":null,"SCRIPTED":null}}}""");

        // Where the service has no price of the model among its changes, there is none to remove.
        changesOf([], "scripted", price: null).Should().Be("{}");

        static string changesOf(JsonObject known, string model, (decimal Input, decimal Output)? price)
        {
            JsonObject changes = [];

            SettingsJson.ChangePrice(changes, known, model, price);

            return changes.ToJsonString();
        }
    }

    private static JsonObject of(string json) => JsonNode.Parse(json)!.AsObject();
}
