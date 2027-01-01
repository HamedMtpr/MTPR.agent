using MTPR.Agent.Core.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class PackageVersionPlacesTests : UnitTest
{
    private const string app = "src/App/App.csproj";
    private const string lib = "src/Lib/Lib.csproj";
    private const string build = "Directory.Build.props";
    private const string central = "Directory.Packages.props";

    [Fact]
    public void Of_Should_ReturnThePlaceItself_When_TheVersionIsWrittenThere()
    {
        var declaration = versionOf("3.1.1");

        new PackageVersionPlaces([new(build, "SerilogVersion", "2.0.0", 40)]).Of(declaration).Should().Equal(declaration);
    }

    [Theory]
    [InlineData("$(SerilogVersion)")]
    [InlineData("$(SERILOGversion)")]
    public void Of_Should_ReturnEveryPlaceThatSetsTheProperty(string version)
    {
        var places = new PackageVersionPlaces(
        [
            new(build, "SerilogVersion", "3.1.1", 40),
            new(build, "PollyVersion", "8.2.0", 80),
            new("eng/Versions.props", "serilogVersion", "3.0.0", 60)
        ]);

        // Each place is one of the package now, with the property instead of the item.
        places.Of(versionOf(version)).Should().Equal(
            new PackageDeclaration(build, "SerilogVersion", "Serilog", "3.1.1", 40),
            new PackageDeclaration("eng/Versions.props", "serilogVersion", "Serilog", "3.0.0", 60));
    }

    [Theory]
    [InlineData(app, app, true)]
    [InlineData(app, build, true)]
    [InlineData(app, lib, false)]
    [InlineData(central, central, true)]
    [InlineData(central, build, true)]
    [InlineData(central, lib, true)]
    public void Of_Should_LeaveOutOnlyWhatAnotherProjectSets(string file, string definingFile, bool isFollowed)
    {
        var places = new PackageVersionPlaces([new(definingFile, "SerilogVersion", "3.1.1", 40)]);

        places.Of(versionOf("$(SerilogVersion)", file)).Should().HaveCount(isFollowed ? 1 : 0);
    }

    [Fact]
    public void Of_Should_LeaveOutAPlaceThatClearsTheProperty()
    {
        var places = new PackageVersionPlaces([new(build, "SerilogVersion", string.Empty, 40), new(app, "SerilogVersion", "3.1.1", 60)]);

        places.Of(versionOf("$(SerilogVersion)")).Should().ContainSingle().Which.File.Should().Be(app);
    }

    [Theory]
    [InlineData("$(PollyVersion)")]
    [InlineData("$( SerilogVersion )")]
    [InlineData("[$(SerilogVersion)]")]
    [InlineData("$(SerilogVersion)-beta")]
    [InlineData("$(SerilogVersion.Trim())")]
    public void Of_Should_ReturnNothing_When_TheVersionIsNotOnePropertyThatTheWorkspaceSets(string version)
    {
        new PackageVersionPlaces([new(build, "SerilogVersion", "3.1.1", 40)]).Of(versionOf(version)).Should().BeEmpty();
    }

    [Fact]
    public void Of_Should_ReturnNothing_When_OnePlaceTakesTheValueFromAnotherProperty()
    {
        var places = new PackageVersionPlaces([new(build, "SerilogVersion", "3.1.1", 40), new(app, "SerilogVersion", "$(NextVersion)", 60)]);

        places.Of(versionOf("$(SerilogVersion)")).Should().BeEmpty();
    }

    private static PackageDeclaration versionOf(string version, string file = app) => new(file, "PackageReference", "Serilog", version, 120);
}
