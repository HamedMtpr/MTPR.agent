using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Paths;

public sealed class DirectoryIdentityTests : WorkspaceTestBase
{
    private static CancellationToken token => TestContext.Current.CancellationToken;

    [Fact]
    public void Of_Should_BeTheSame_ForEveryWayToWriteAPath()
    {
        var directory = create("Project");
        var root = Path.GetPathRoot(directory)!;
        string[] ways =
        [
            directory + Path.DirectorySeparatorChar,
            directory + Path.AltDirectorySeparatorChar,
            Path.Combine(directory, "."),
            Path.Combine(directory, "src", ".."),
            Path.Combine(Root, "other", "..", "Project"),
            Path.GetRelativePath(Environment.CurrentDirectory, directory),
            root.ToLowerInvariant() + directory[root.Length..],
        ];

        ways.Select(DirectoryIdentity.Of).Should().AllBe(DirectoryIdentity.Of(directory));
    }

    [Fact]
    public async Task Of_Should_BeTheOneOfTheTarget_ForALink_AndForADirectoryBelowIt()
    {
        var target = create("target");
        var project = create("target", "project");
        var link = PathOf("link");
        await DirectoryLink.CreateAsync(link, target, token);

        DirectoryIdentity.Of(link).Should().Be(DirectoryIdentity.Of(target));
        DirectoryIdentity.Of(Path.Combine(link, "project")).Should().Be(DirectoryIdentity.Of(project)).And.NotBe(DirectoryIdentity.Of(target));
    }

    [Fact]
    public async Task Of_Should_TellTwoDirectoriesApart_WhoseNamesDifferOnlyInTheirCase()
    {
        var (upper, lower) = await TestDirectory.CreateTwinsAsync(PathOf("twins"), token);

        DirectoryIdentity.Of(upper).Should().NotBe(DirectoryIdentity.Of(lower));
        DirectoryIdentity.Of(Path.Combine(lower, ".")).Should().Be(DirectoryIdentity.Of(lower));
    }

    [Fact]
    public void Of_Should_FollowTheFileSystem_ForAPathInAnotherCase()
    {
        var directory = create("Project", ".Hidden");
        File.SetAttributes(directory, File.GetAttributes(directory) | FileAttributes.Hidden);

        assertFollowed(directory, PathOf(Path.Combine("pROJECT", ".hIDDEN")));
    }

    [Fact]
    public void Of_Should_FollowTheFileSystem_ForTheTwoFormsOfAnAccentedLetter()
    {
        // The letter is one character in the first name, and in the second one it is an E with an accent after it.
        var composed = create("Caf\u00c9");
        var decomposed = PathOf("CafE\u0301");

        assertFollowed(composed, decomposed);

        // Windows and Linux keep two directories under these names, and then each path names its own one.
        Directory.CreateDirectory(decomposed);

        assertFollowed(composed, PathOf("cAF\u00e9"));
        (DirectoryIdentity.Of(composed) == DirectoryIdentity.Of(decomposed)).Should().Be(Directory.GetDirectories(Root).Length == 1);
    }

    [Fact]
    public void Of_Should_BearANameThatIsNoText_NextToTheDirectory()
    {
        // Windows allows half of a surrogate pair in a name.
        var directory = create("project");
        create("\ud800");

        DirectoryIdentity.Of(directory).Should().EndWith("project");
    }

    [Fact]
    public void Of_Should_KeepTheNameAsWritten_WhenTheDirectoryAboveCannotBeListed()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("The mode of a directory keeps nobody from listing it on Windows.");

            // The analyzer of the platforms does not know that a skipped test ends here.
            return;
        }

        var parent = create("parent");
        var directory = create("parent", "project");
        File.SetUnixFileMode(parent, UnixFileMode.UserExecute);

        try
        {
            DirectoryIdentity.Of(directory).Should().Be(Path.Combine(DirectoryIdentity.Of(parent), "project"));
        }
        finally
        {
            File.SetUnixFileMode(parent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void Of_Should_BeTheFullPathAsWritten_ForADirectoryThatDoesNotExist()
    {
        var missing = Path.GetFullPath(PathOf("Missing"));

        DirectoryIdentity.Of(Path.Combine(missing, "deeper", "..") + Path.DirectorySeparatorChar).Should().Be(missing);
    }

    private string create(params string[] names) => Directory.CreateDirectory(Path.Combine([Root, .. names])).FullName;

    // The path names the directory exactly where the file system finds the directory by it.
    private static void assertFollowed(string directory, string path) =>
        (DirectoryIdentity.Of(path) == DirectoryIdentity.Of(directory)).Should().Be(Directory.Exists(path));
}
