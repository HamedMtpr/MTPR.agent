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
}
