using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests;

public sealed class ProviderProfileTests : UnitTest
{
    [Fact]
    public void Profiles_Should_NameTheProvidersAndTheirPaths()
    {
        ProviderProfile.All.Select(profile => (profile.Name, profile.BasePath, profile.KeyRequired)).Should().Equal(
            ("openai", "openai/v1/", true),
            ("gapgpt", "gapgpt/v1/", true),
            ("openai-compatible", "openai-compatible/v1/", true),
            ("local", "local/v1/", false),
            ("anthropic", "anthropic/v1/", true),
            ("google", "google/v1beta/", true));
        ProviderProfile.All.Should().Equal(
            ProviderProfile.OpenAi, ProviderProfile.GapGpt, ProviderProfile.OpenAiCompatible, ProviderProfile.Local, ProviderProfile.Anthropic, ProviderProfile.Google);
    }
}
