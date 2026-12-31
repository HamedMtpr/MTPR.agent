using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Paths;

public sealed class EntryNameTests : WorkspaceTestBase
{
    [Fact]
    public void ListIn_Should_ReturnTheNamesOfEveryEntry()
    {
        Directory.CreateDirectory(PathOf("Source"));
        File.WriteAllText(PathOf("App.cs"), "content");
        File.WriteAllText(PathOf(".hidden"), "content");
        File.SetAttributes(PathOf(".hidden"), FileAttributes.Hidden);

        EntryName.ListIn(Root).Should().BeEquivalentTo("Source", "App.cs", ".hidden");
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("App.cs")]
    public void ListIn_Should_ReturnNothing_When_NoDirectoryHasThePath(string name)
    {
        File.WriteAllText(PathOf("App.cs"), "content");

        EntryName.ListIn(PathOf(name)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("App.cs", "App.cs")]
    [InlineData("Missing.cs", "Missing.cs")]
    public void AsKept_Should_KeepAName_ThatTheDirectoryShows_OrThatFindsNothing(string name, string expected)
    {
        File.WriteAllText(PathOf("App.cs"), "content");

        EntryName.AsKept(Root, name, EntryName.ListIn(Root)).Should().Be(expected);
    }

    [Fact]
    public void AsKept_Should_FollowTheFileSystem_ForANameInAnotherCase()
    {
        File.WriteAllText(PathOf("App.cs"), "content");

        EntryName.AsKept(Root, "APP.CS", EntryName.ListIn(Root)).Should().Be(File.Exists(PathOf("APP.CS")) ? "App.cs" : "APP.CS");
    }

    [Fact]
    public void AsKept_Should_TakeTheNameFromTheList_When_TheNameFindsAnEntry()
    {
        File.WriteAllText(PathOf("App.cs"), "content");

        EntryName.AsKept(Root, "App.cs", new HashSet<string> { "Other.cs", "APP.cs" }).Should().Be("APP.cs");
    }

    [Fact]
    public void AsKept_Should_PreferTheSameFormOfAnAccentedLetter()
    {
        // The letter is one character in the first name of the list, and in the second one it is an E with an accent after it.
        const string composed = "Caf\u00c9";
        const string decomposed = "CafE\u0301";
        File.WriteAllText(PathOf("caf\u00e9"), "content");
        File.WriteAllText(PathOf("cafe\u0301"), "content");

        EntryName.AsKept(Root, "caf\u00e9", new HashSet<string> { decomposed, composed }).Should().Be(composed);
        EntryName.AsKept(Root, "cafe\u0301", new HashSet<string> { composed, decomposed }).Should().Be(decomposed);
        EntryName.AsKept(Root, "caf\u00e9", new HashSet<string> { decomposed }).Should().Be(decomposed);
    }

    [Fact]
    public void AsKept_Should_KeepAName_ThatFindsAnEntryWhichTheListDoesNotShow()
    {
        // The directory may not be listed, or the name is the short one that Windows gives to a file besides its own.
        File.WriteAllText(PathOf("App.cs"), "content");

        EntryName.AsKept(Root, "App.cs", new HashSet<string>()).Should().Be("App.cs");
        EntryName.AsKept(Root, "App.cs", new HashSet<string> { "Other.cs" }).Should().Be("App.cs");
    }

    [Theory]
    [InlineData("App.cs", "App.cs", true)]
    [InlineData("App.cs", "Other.cs", false)]
    [InlineData("Missing.cs", "Missing.cs", true)]
    [InlineData("Missing.cs", "missing.cs", false)]
    public void AreOne_Should_TellWhetherTwoNamesFindOneEntry(string name, string other, bool expected)
    {
        File.WriteAllText(PathOf("App.cs"), "content");

        EntryName.AreOne(Root, name, other).Should().Be(expected);
    }

    [Fact]
    public void AreOne_Should_FollowTheFileSystem_ForANameInAnotherCase()
    {
        Directory.CreateDirectory(PathOf("Source"));

        EntryName.AreOne(Root, "Source", "SOURCE").Should().Be(Directory.Exists(PathOf("SOURCE")));
    }

    [Fact]
    public async Task AreOne_Should_TellTwoEntriesApart_WhoseNamesDifferOnlyInTheirCase()
    {
        var parent = PathOf("twins");
        await TestDirectory.CreateTwinsAsync(parent, TestContext.Current.CancellationToken);

        EntryName.AreOne(parent, "Project", "project").Should().BeFalse();

        // A third name finds neither of them.
        EntryName.AreOne(parent, "Project", "PROJECT").Should().BeFalse();
        EntryName.AsKept(parent, "PROJECT", EntryName.ListIn(parent)).Should().Be("PROJECT");
    }
}
