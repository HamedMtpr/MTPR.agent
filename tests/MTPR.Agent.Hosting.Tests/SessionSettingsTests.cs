using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionSettingsTests : UnitTest
{
    [Fact]
    public void Settings_Should_KeepTheFilesAsTheyWereGiven()
    {
        List<string> files = ["shared.json", "own.json"];
        Dictionary<string, string> environment = new() { ["MTPR_AGENT_MODEL"] = "scripted" };

        SessionSettings actual = new(files, environment);

        files.Add("later.json");
        actual.Files.Should().Equal("shared.json", "own.json");
        actual.Environment.Should().BeSameAs(environment);
    }

    [Fact]
    public void Settings_Should_NeedFilesAndEnvironment()
    {
        var withoutFiles = () => new SessionSettings(null!, new Dictionary<string, string>());
        var withoutEnvironment = () => new SessionSettings([], null!);

        withoutFiles.Should().Throw<ArgumentNullException>().WithParameterName("files");
        withoutEnvironment.Should().Throw<ArgumentNullException>().WithParameterName("environment");
    }
}
