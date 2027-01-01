using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.Repositories;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Paths;

public sealed class PathIdentityTests : RepositoryTestBase
{
    private const string impossible = "src\\\0.cs";

    private static CancellationToken token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("src/App/App.csproj")]
    [InlineData("./src/App/App.csproj")]
    [InlineData("src//App/./App.csproj")]
    [InlineData("src/Other/../App/App.csproj")]
    [InlineData("src\\App\\App.csproj")]
    [InlineData(".\\src\\Other\\..\\App/App.csproj")]
    [InlineData("src/App/App.csproj/")]
    public void Of_Should_BeOneText_HoweverThePathIsWritten(string path)
    {
        const string expected = "src/App/App.csproj";

        // What is only another way to write a path needs neither the file nor the workspace.
        new PathIdentity(Root).Of(path).Should().Be(expected);
        new PathIdentity(workspaceRoot: null).Of(path).Should().Be(expected);

        WriteFile(expected, "<Project />");

        new PathIdentity(Root).Of(path).Should().Be(expected);
        new PathIdentity(Root + Path.DirectorySeparatorChar).Of(path).Should().Be(expected);
    }

    [Fact]
    public void Of_Should_BeTheSame_ForTheFullPath()
    {
        PathIdentity places = new(Root);

        places.Of(PathOf("src/App.cs")).Should().Be("src/App.cs");
        places.OfPlace(PathOf("src/App.cs")).Should().Be("src/App.cs");
        places.AreOne(PathOf("src/App.cs"), "src/App.cs").Should().BeTrue();
    }

    [Fact]
    public void Of_Should_BeTheSame_ForTheShortNameThatWindowsGives()
    {
        WriteFile("A long directory/App.csproj", "<Project />");
        Assert.SkipUnless(File.Exists(PathOf("ALONGD~1/App.csproj")), "The file system gives no short names.");

        new PathIdentity(Root).Of("ALONGD~1/App.csproj").Should().Be("A long directory/App.csproj");
    }

    [Theory]
    [InlineData(".")]
    [InlineData("./")]
    [InlineData("src/..")]
    public void Of_Should_BeADot_ForTheWorkspace(string path)
    {
        PathIdentity places = new(Root);

        places.Of(path).Should().Be(".");
        places.Of(Root).Should().Be(".");
    }

    [Fact]
    public void Of_Should_StayEmpty_ForAnEmptyPath()
    {
        PathIdentity places = new(Root);

        // An empty target stands for what the command finds by itself, and an empty changed path for a place that nobody knows.
        places.Of(string.Empty).Should().BeEmpty();
        places.AreOne(string.Empty, string.Empty).Should().BeTrue();
        places.AreOne(string.Empty, ".").Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Of_Should_KeepAPathThatNoFileCanHave(bool isKnown)
    {
        PathIdentity places = new(isKnown ? Root : null);

        places.Of(impossible).Should().Be(impossible);
        places.AreOne(impossible, "src/App.cs").Should().BeFalse();
    }

    [Fact]
    public void Of_Should_FollowTheFileSystem_WhenOnlyTheCaseOfThePathDiffers()
    {
        WriteFile("src/App.cs", "content");
        PathIdentity places = new(Root);
        var isFound = File.Exists(PathOf("SRC/app.CS"));

        places.AreOne("src/App.cs", "SRC/app.CS").Should().Be(isFound);
        places.Of("SRC/app.CS").Should().Be(isFound ? "src/App.cs" : "SRC/app.CS");

        // A file that does not exist has the name of its directory all the same.
        places.Of("SRC/New.cs").Should().Be(isFound ? "src/New.cs" : "SRC/New.cs");
    }

    [Fact]
    public void AreOne_Should_BeFalse_WhenOnlyTheCaseDiffers_AndNothingHasThePath()
    {
        WriteFile("src/App.cs", "content");

        new PathIdentity(Root).AreOne("src/Missing.cs", "src/missing.cs").Should().BeFalse();
        new PathIdentity(workspaceRoot: null).AreOne("src/App.cs", "SRC/App.cs").Should().BeFalse();
    }

    [Fact]
    public async Task Of_Should_TellTwoProjectsApart_WhoseNamesDifferOnlyInTheirCase()
    {
        await TestDirectory.CreateTwinsAsync(PathOf("src"), token);
        WriteFile("src/Project/App.csproj", "<Project />");
        WriteFile("src/project/App.csproj", "<Project />");
        PathIdentity places = new(Root);

        places.Of("src/Project/App.csproj").Should().Be("src/Project/App.csproj");
        places.Of("./src/project/App.csproj").Should().Be("src/project/App.csproj");
        places.AreOne("src/Project/App.csproj", "src/project/App.csproj").Should().BeFalse();
    }

    [Fact]
    public async Task Of_Should_TellTheWorkspaceFromItsNeighbor_WhoseNameDiffersOnlyInItsCase()
    {
        var (upper, _) = await TestDirectory.CreateTwinsAsync(PathOf("twins"), token);
        PathIdentity places = new(upper);

        places.Of("../Project/App.cs").Should().Be("App.cs");
        places.Of("../project/App.cs").Should().Be("../project/App.cs");
    }

    [Fact]
    public async Task Of_Should_TellALinkFromThePlaceBehindIt()
    {
        WriteFile("real/App.csproj", "<Project />");
        await DirectoryLink.CreateAsync(PathOf("link"), PathOf("real"), token);
        PathIdentity places = new(Root);

        places.Of("./link/App.csproj").Should().Be("link/App.csproj");
        places.AreOne("link/App.csproj", "real/App.csproj").Should().BeFalse();
    }

    [Fact]
    public void OfReported_Should_BeTheTextOfTheFile()
    {
        WriteFile("bin/App.dll", "content");
        PathIdentity places = new(Root);

        places.OfReported(PathOf("bin/App.dll")).Should().Be("bin/App.dll");
        places.OfReported(PathOf("bin/Missing.dll")).Should().Be("bin/Missing.dll");
    }

    [Fact]
    public async Task OfReported_Should_RecognizeTheWorkspace_WhenTheProgramNamesThePlaceBehindItsLink()
    {
        WriteFile("real/bin/App.dll", "content");
        await DirectoryLink.CreateAsync(PathOf("link"), PathOf("real"), token);
        PathIdentity places = new(PathOf("link"));

        places.OfReported(PathOf("link/bin/App.dll")).Should().Be("bin/App.dll");
        places.OfReported(PhysicalPath.Resolve(PathOf("real/bin/App.dll"))).Should().Be("bin/App.dll");
    }

    [Fact]
    public void OfReported_Should_NameAFileOutsideOfTheWorkspace_ByTheWayToIt()
    {
        var workspace = Directory.CreateDirectory(PathOf("workspace")).FullName;

        // A project can write its output into a directory next to the workspace.
        new PathIdentity(workspace).OfReported(PathOf("artifacts/App.dll")).Should().Be("../artifacts/App.dll");
    }

    [Fact]
    public void Of_Should_NotLookForAPlaceOutsideOfTheWorkspace()
    {
        WriteFile("Outside/App.cs", "content");
        var workspace = Directory.CreateDirectory(PathOf("workspace")).FullName;

        // Also where the file system finds the file in this case, the name stays as it is written, because nobody asks.
        new PathIdentity(workspace).Of("../OUTSIDE/App.cs").Should().Be("../OUTSIDE/App.cs");
    }

    [Fact]
    public void Of_Should_AnswerForTheMomentOfItsFirstAnswer()
    {
        PathIdentity places = new(Root);

        places.Of("src/App.cs").Should().Be("src/App.cs");
        WriteFile("Src/App.cs", "content");

        places.Of("src/App.cs").Should().Be("src/App.cs");
        new PathIdentity(Root).Of("src/App.cs").Should().Be(File.Exists(PathOf("src/App.cs")) ? "Src/App.cs" : "src/App.cs");
    }

    [Theory]
    [InlineData(".", true)]
    [InlineData("App.cs", true)]
    [InlineData("src/App.cs", true)]
    [InlineData("..App.cs", true)]
    [InlineData("..src/App.cs", true)]
    [InlineData("..", false)]
    [InlineData("../App.cs", false)]
    [InlineData("../../src/App.cs", false)]
    public void IsInWorkspace_Should_ReadThePlaceFromItsText(string place, bool expected)
    {
        PathIdentity.IsInWorkspace(place).Should().Be(expected);
    }

    [Fact]
    public void IsInWorkspace_Should_BeFalse_ForAFullPath()
    {
        PathIdentity.IsInWorkspace(RepositoryPath.WithSlashes(PathOf("App.cs"))).Should().BeFalse();
    }
}
