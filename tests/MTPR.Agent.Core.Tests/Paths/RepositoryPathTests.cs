using MTPR.Agent.Core.Paths;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Paths;

public sealed class RepositoryPathTests : UnitTest
{
    private static readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-paths", "root");

    [Theory]
    [InlineData("")]
    [InlineData("file.txt")]
    [InlineData("nested/file.txt")]
    [InlineData("nested/../file.txt")]
    [InlineData("..file.txt")]
    public void IsInside_Should_ReturnTrue_When_PathIsRootOrBelowIt(string relative)
    {
        var actual = RepositoryPath.IsInside(root, Path.Combine(root, relative));

        actual.Should().BeTrue();
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../sibling")]
    [InlineData("../root-other/file.txt")]
    [InlineData("nested/../../sibling/file.txt")]
    public void IsInside_Should_ReturnFalse_When_PathLeavesRoot(string relative)
    {
        var actual = RepositoryPath.IsInside(root, Path.Combine(root, relative));

        actual.Should().BeFalse();
    }

    [Fact]
    public void IsInside_Should_CompareFullPaths_When_PathsAreRelative()
    {
        var inside = RepositoryPath.IsInside("workspace", Path.Combine("workspace", "extensions"));
        var outside = RepositoryPath.IsInside("workspace", "extensions");

        inside.Should().BeTrue();
        outside.Should().BeFalse();
    }

    [Fact]
    public async Task IsInside_Should_TellTwoDirectoriesApart_WhenOnlyTheCaseOfTheirNamesDiffers()
    {
        var parent = Path.Combine(Path.GetTempPath(), $"mtpr-inside-{Guid.NewGuid():N}");

        try
        {
            var (upper, lower) = await TestDirectory.CreateTwinsAsync(parent, TestContext.Current.CancellationToken);

            RepositoryPath.IsInside(upper, lower).Should().BeFalse();
            RepositoryPath.IsInside(upper, Path.Combine(lower, "src", "App.cs")).Should().BeFalse();
            RepositoryPath.IsInside(upper, Path.Combine(upper, "src", "App.cs")).Should().BeTrue();
        }
        finally
        {
            TestDirectory.Delete(parent);
        }
    }

    [Fact]
    public void IsInside_Should_FollowTheFileSystem_WhenTheRootIsWrittenInAnotherCase()
    {
        var parent = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"mtpr-inside-{Guid.NewGuid():N}")).FullName;

        try
        {
            var directory = Directory.CreateDirectory(Path.Combine(parent, "Project")).FullName;
            var otherCase = Path.Combine(parent, "PROJECT");

            RepositoryPath.IsInside(directory, Path.Combine(otherCase, "src", "App.cs")).Should().Be(Directory.Exists(otherCase));
        }
        finally
        {
            TestDirectory.Delete(parent);
        }
    }

    [Theory]
    [InlineData("src/App.cs")]
    [InlineData("")]
    public void IsInside_Should_AcceptARootThatEndsWithASeparator(string relative)
    {
        var rootWithSeparator = root + Path.DirectorySeparatorChar;

        RepositoryPath.IsInside(rootWithSeparator, Path.Combine(root, relative)).Should().BeTrue();
        RepositoryPath.IsInside(root, Path.Combine(rootWithSeparator, relative)).Should().BeTrue();
        RepositoryPath.IsInside(Path.GetPathRoot(root)!, root).Should().BeTrue();
    }

    [Theory]
    [InlineData("", ".")]
    [InlineData("src/..", ".")]
    [InlineData("src/App.cs", "src/App.cs")]
    [InlineData("src//App/", "src/App")]
    [InlineData("..", "..")]
    [InlineData("../sibling/App.cs", "../sibling/App.cs")]
    [InlineData("src/../../sibling", "../sibling")]
    [InlineData("../root-other", "../root-other")]
    public void ToRelative_Should_BeTheWayFromTheDirectoryToThePlace(string relative, string expected)
    {
        RepositoryPath.ToRelative(root, Path.Combine(root, relative)).Should().Be(expected);
        RepositoryPath.ToRelative(root + Path.DirectorySeparatorChar, Path.Combine(root, relative)).Should().Be(expected);
    }

    [Fact]
    public void ToRelative_Should_StartAtTheRootOfADrive()
    {
        var drive = Path.GetPathRoot(root)!;

        RepositoryPath.ToRelative(drive, Path.Combine(drive, "src", "App.cs")).Should().Be("src/App.cs");
        RepositoryPath.ToRelative(Path.Combine(drive, "src"), Path.Combine(drive, "App.cs")).Should().Be("../App.cs");
        RepositoryPath.ToRelative(drive, drive).Should().Be(".");
    }

    [Fact]
    public async Task ToRelative_Should_LeaveTheDirectory_ForItsNeighborWhoseNameDiffersOnlyInItsCase()
    {
        var parent = Path.Combine(Path.GetTempPath(), $"mtpr-relative-{Guid.NewGuid():N}");

        try
        {
            var (upper, lower) = await TestDirectory.CreateTwinsAsync(parent, TestContext.Current.CancellationToken);

            RepositoryPath.ToRelative(upper, Path.Combine(lower, "App.cs")).Should().Be("../project/App.cs");
            RepositoryPath.ToRelative(upper, Path.Combine(upper, "App.cs")).Should().Be("App.cs");
        }
        finally
        {
            TestDirectory.Delete(parent);
        }
    }

    [Fact]
    public void ToRelative_Should_NameAPlaceOnAnotherDriveOrShare_ByItsFullPath()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has more than one drive.");

        (string Directory, string Place, string Expected)[] ways =
        [
            (@"C:\workspace", @"D:\other\App.cs", "D:/other/App.cs"),
            (@"C:\workspace", @"\\server\share\App.cs", "//server/share/App.cs"),
            (@"\\server\share\workspace", @"\\server\other\App.cs", "//server/other/App.cs"),
            (@"\\server\share\workspace", @"\\server\share\App.cs", "../App.cs"),

            // The case of a drive letter and of the name of a share has no meaning.
            (@"C:\workspace", @"c:\workspace\App.cs", "App.cs"),
            (@"\\server\share\workspace", @"\\SERVER\Share\workspace\App.cs", "App.cs"),
        ];

        foreach (var (directory, place, expected) in ways)
        {
            RepositoryPath.ToRelative(directory, place).Should().Be(expected, place);
            RepositoryPath.IsInside(directory, place).Should().Be(expected == "App.cs", place);
        }
    }

    [Theory]
    [InlineData("", "../Lib/Lib.csproj", "../Lib/Lib.csproj")]
    [InlineData("src/App", "../Lib/Lib.csproj", "src/Lib/Lib.csproj")]
    [InlineData("src/App", "..\\Lib\\Lib.csproj", "src/Lib/Lib.csproj")]
    public void Resolve_Should_FindWhatAProjectRefersTo(string directory, string reference, string expected)
    {
        RepositoryPath.Resolve(root, Path.Combine(root, directory), reference).Should().Be(expected);
    }

    [Theory]
    [InlineData("src/App/App.csproj", "src/App")]
    [InlineData("App.csproj", "")]
    [InlineData("", "")]
    [InlineData("../App.csproj", "..")]
    public void DirectoryOf_Should_BeThePathWithoutItsLastName(string path, string expected)
    {
        RepositoryPath.DirectoryOf(path).Should().Be(expected);
    }

    [Theory]
    [InlineData("src/Order.cs", true, true)]
    [InlineData("src/Order.CS", true, true)]
    [InlineData("src/Order.fs", true, false)]
    [InlineData("src/Order.Fs", true, false)]
    [InlineData("src/Order.vb", true, false)]
    [InlineData("src/Order.VB", true, false)]
    [InlineData("src/Order.csproj", false, false)]
    [InlineData("src/Order.cs.bak", false, false)]
    [InlineData("src/cs", false, false)]
    public void IsSource_Should_RecognizeTheLanguagesOfDotnet_HoweverTheExtensionIsWritten(string path, bool isSource, bool isCSharp)
    {
        RepositoryPath.IsSource(path).Should().Be(isSource);
        RepositoryPath.IsCSharpSource(path).Should().Be(isCSharp);
    }

    [Theory]
    [InlineData("README.md", true)]
    [InlineData("docs/Guide.MD", true)]
    [InlineData("docs/guide.markdown", true)]
    [InlineData("docs/guide.txt", false)]
    [InlineData("docs/guide.md.bak", false)]
    [InlineData("docs/md", false)]
    public void IsMarkdown_Should_RecognizeMarkdownFiles(string path, bool expected)
    {
        var actual = RepositoryPath.IsMarkdown(path);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("src/Shop/Order.cs", ".", true)]
    [InlineData("src/Shop/Order.cs", "src/Shop/Order.cs", true)]
    [InlineData("src/Shop/Order.cs", "SRC/shop/ORDER.cs", false)]
    [InlineData("src/Shop/Order.cs", "src/Shop", true)]
    [InlineData("src/Shop/Order.cs", "src", true)]
    [InlineData("src/Shop/Order.cs", "src/Sho", false)]
    [InlineData("src/Shop/Order.cs", "src/Shop/Order.cs/more", false)]
    [InlineData("src/Shop/Order.cs", "tests", false)]
    public void IsAtOrBelow_Should_TellWhetherAPathIsALocationOrLiesBelowIt(string path, string location, bool expected)
    {
        var actual = RepositoryPath.IsAtOrBelow(path, location);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("tests/OrderTests.cs", true)]
    [InlineData("test/OrderTests.cs", true)]
    [InlineData("TESTS/Shop/OrderTests.cs", true)]
    [InlineData("src/Shop.Tests/OrderTests.cs", true)]
    [InlineData("src/shop.tests/Orders/OrderTests.cs", true)]
    [InlineData("src/Shop/OrderTests.cs", false)]
    [InlineData("src/Contests/Order.cs", false)]
    [InlineData("src/Shop.Testing/Order.cs", false)]
    [InlineData("Tests.cs", false)]
    public void IsTestPath_Should_RecognizeDirectoriesOfTestCode(string path, bool expected)
    {
        var actual = RepositoryPath.IsTestPath(path);

        actual.Should().Be(expected);
    }
}
