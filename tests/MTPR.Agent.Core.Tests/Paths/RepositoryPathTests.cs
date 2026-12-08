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
    [InlineData("src/Shop/Order.cs", "SRC/shop/ORDER.cs", true)]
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
