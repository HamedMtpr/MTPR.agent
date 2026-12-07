using MTPR.Agent.Core.Models.Extensions;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionConfigurationTests : UnitTest
{
    [Fact]
    public void Default_Should_EnableExtensionWithoutSettings()
    {
        var actual = ExtensionConfiguration.Default;

        actual.Enabled.Should().BeTrue();
        actual.Settings.GetRawText().Should().Be("{}");
    }

    [Fact]
    public void ToString_Should_OmitSettings_BecauseTheyMayContainSecrets()
    {
        var configuration = new ExtensionConfiguration(true, JsonTestData.Parse("""{ "apiKey": "secret-value" }"""));

        var actual = configuration.ToString();

        actual.Should().Be("ExtensionConfiguration { Enabled = True }");
    }
}
