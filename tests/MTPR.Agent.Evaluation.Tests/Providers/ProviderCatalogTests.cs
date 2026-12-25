using MTPR.Agent.Evaluation.Providers;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.Providers.Anthropic;
using MTPR.Agent.Providers.GapGpt;
using MTPR.Agent.Providers.Google;
using MTPR.Agent.Providers.OpenAi;
using MTPR.Agent.Providers.OpenAiCompatible;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Providers;

public sealed class ProviderCatalogTests : UnitTest
{
    [Fact]
    public void Names_Should_BeTheNamesUnderWhichTheSimulatorStandsInForTheProviders() =>
        ProviderCatalog.Names.Should().BeEquivalentTo(ProviderProfile.All.Select(profile => profile.Name));

    [Theory]
    [InlineData("gapgpt", typeof(GapGptLanguageModel), "https://api.gapgpt.app/v1/")]
    [InlineData("openai", typeof(OpenAiLanguageModel), "https://api.openai.com/v1/")]
    [InlineData("openai-compatible", typeof(OpenAiCompatibleLanguageModel), "http://localhost:11434/v1/")]
    [InlineData("local", typeof(OpenAiCompatibleLanguageModel), "http://localhost:11434/v1/")]
    [InlineData("anthropic", typeof(AnthropicLanguageModel), "https://api.anthropic.com/v1/")]
    [InlineData("google", typeof(GoogleLanguageModel), "https://generativelanguage.googleapis.com/v1beta/")]
    public void Catalog_Should_CreateTheProvider_AndKnowTheAddressOfItsService(string name, Type expected, string address)
    {
        using HttpClient http = new();

        ProviderCatalog.Create(name, http, "a key").Should().BeOfType(expected);
        ProviderCatalog.AddressOf(name).Should().Be(address);
    }

    [Fact]
    public void Catalog_Should_RefuseANameThatItDoesNotKnow()
    {
        using HttpClient http = new();
        const string expected = "The provider 'mistral' is not known. The providers are 'gapgpt', 'openai', 'openai-compatible', 'local', 'anthropic', 'google'.";

        var create = () => ProviderCatalog.Create("mistral", http, "a key");
        var address = () => ProviderCatalog.AddressOf("mistral");
        var profile = () => ProviderCatalog.ProfileOf("mistral");

        create.Should().Throw<EvaluationException>().WithMessage(expected);
        address.Should().Throw<EvaluationException>().WithMessage(expected);
        profile.Should().Throw<EvaluationException>().WithMessage(expected);
    }

    [Fact]
    public void Catalog_Should_KnowEveryProvider_AsTheSimulatorDoes()
    {
        ProviderCatalog.Names.Select(ProviderCatalog.ProfileOf).Should().BeEquivalentTo(ProviderProfile.All);
        ProviderCatalog.ProfileOf("anthropic").Should().Be(ProviderProfile.Anthropic);
    }

    [Fact]
    public void Default_Should_BeTheFirstProviderOfTheAgent() => ProviderCatalog.Default.Should().Be("gapgpt");
}
