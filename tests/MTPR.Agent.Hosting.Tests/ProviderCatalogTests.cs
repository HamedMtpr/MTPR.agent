using MTPR.Agent.Providers.Anthropic;
using MTPR.Agent.Providers.GapGpt;
using MTPR.Agent.Providers.Google;
using MTPR.Agent.Providers.OpenAi;
using MTPR.Agent.Providers.OpenAiCompatible;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

public sealed class ProviderCatalogTests : UnitTest
{
    [Theory]
    [InlineData("gapgpt", typeof(GapGptLanguageModel), "https://api.gapgpt.app/v1/", true)]
    [InlineData("openai", typeof(OpenAiLanguageModel), "https://api.openai.com/v1/", true)]
    [InlineData("openai-compatible", typeof(OpenAiCompatibleLanguageModel), "http://localhost:11434/v1/", true)]
    [InlineData("local", typeof(OpenAiCompatibleLanguageModel), "http://localhost:11434/v1/", false)]
    [InlineData("anthropic", typeof(AnthropicLanguageModel), "https://api.anthropic.com/v1/", true)]
    [InlineData("google", typeof(GoogleLanguageModel), "https://generativelanguage.googleapis.com/v1beta/", true)]
    public void Catalog_Should_CreateTheProvider_AndKnowTheAddressOfItsService_AndWhetherItAsksForAKey(string name, Type expected, string address, bool needsKey)
    {
        using HttpClient http = new();

        ProviderCatalog.Create(name, http, "a key").Should().BeOfType(expected);
        ProviderCatalog.AddressOf(name).Should().Be(address);
        ProviderCatalog.NeedsKey(name).Should().Be(needsKey);
    }

    [Fact]
    public void Catalog_Should_RefuseANameThatItDoesNotKnow()
    {
        using HttpClient http = new();
        const string expected = "The provider 'mistral' is not known. The providers are 'gapgpt', 'openai', 'openai-compatible', 'local', 'anthropic', 'google'.";

        var create = () => ProviderCatalog.Create("mistral", http, "a key");
        var address = () => ProviderCatalog.AddressOf("mistral");
        var needsKey = () => ProviderCatalog.NeedsKey("mistral");

        create.Should().Throw<HostingException>().WithMessage(expected).Which.Problem.Should().Be(HostingProblem.Invalid);
        address.Should().Throw<HostingException>().WithMessage(expected);
        needsKey.Should().Throw<HostingException>().WithMessage(expected);
    }

    [Fact]
    public void Default_Should_BeTheFirstProviderOfTheAgent()
    {
        ProviderCatalog.Default.Should().Be("gapgpt");
        ProviderCatalog.Names.Should().StartWith("gapgpt");
    }
}
