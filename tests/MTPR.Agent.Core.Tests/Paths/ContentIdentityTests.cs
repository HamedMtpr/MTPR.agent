using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Paths;

public sealed class ContentIdentityTests : WorkspaceTestBase
{
    [Fact]
    public void Of_Should_ChangeWithTheContent_AndNotWithTheTime()
    {
        var file = PathOf("a.txt");

        File.WriteAllText(file, "one");
        var first = ContentIdentity.Of(file);
        File.SetLastWriteTimeUtc(file, new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc));
        var touched = ContentIdentity.Of(file);
        File.WriteAllText(file, "two");
        var second = ContentIdentity.Of(file);

        touched.Should().Be(first);
        second.Should().NotBe(first);
        first.Should().MatchRegex("^[0-9A-F]{64}$");
    }

    [Fact]
    public void Of_Should_TellAMissingFile_FromAnEmptyOne()
    {
        File.WriteAllText(PathOf("empty.txt"), string.Empty);

        ContentIdentity.Of(PathOf("missing.txt")).Should().Be("missing");
        ContentIdentity.Of(PathOf("empty.txt")).Should().NotBe("missing");
    }

    [Fact]
    public void Of_Should_NotReadALargeFile_AndIdentifyItByItsLengthAndTime()
    {
        var file = PathOf("large.bin");
        var written = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);

        using (var stream = File.Create(file))
        {
            stream.SetLength((4 * 1024 * 1024) + 1);
        }

        File.SetLastWriteTimeUtc(file, written);
        var first = ContentIdentity.Of(file);
        File.SetLastWriteTimeUtc(file, written.AddSeconds(1));

        first.Should().Be($"4194305 bytes of {written.Ticks}");
        ContentIdentity.Of(file).Should().NotBe(first);
    }

    [Fact]
    public void OfWhole_Should_ChangeWithTheContentOfALargeFile_AndNotWithItsTime()
    {
        var file = PathOf("large.bin");
        var content = new byte[(4 * 1024 * 1024) + 1];
        var written = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);

        File.WriteAllBytes(file, content);
        File.SetLastWriteTimeUtc(file, written);
        var first = ContentIdentity.OfWhole(file);
        File.SetLastWriteTimeUtc(file, written.AddSeconds(1));
        var touched = ContentIdentity.OfWhole(file);
        content[^1] = 1;
        File.WriteAllBytes(file, content);
        File.SetLastWriteTimeUtc(file, written);
        var second = ContentIdentity.OfWhole(file);

        touched.Should().Be(first);
        second.Should().NotBe(first);
        first.Should().MatchRegex("^[0-9A-F]{64}$");
    }

    [Fact]
    public void OfWhole_Should_TellAMissingFile_FromAnEmptyOne()
    {
        File.WriteAllText(PathOf("empty.txt"), string.Empty);

        ContentIdentity.OfWhole(PathOf("missing.txt")).Should().Be(ContentIdentity.Missing);
        ContentIdentity.OfWhole(PathOf("empty.txt")).Should().Be(ContentIdentity.HashOf(PathOf("empty.txt")));
    }
}
