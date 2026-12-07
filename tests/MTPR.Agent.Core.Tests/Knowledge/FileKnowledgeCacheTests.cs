using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class FileKnowledgeCacheTests : WorkspaceTestBase
{
    private const long noLimit = long.MaxValue;

    private readonly List<string> parsed = [];

    [Fact]
    public async Task RefreshAsync_Should_ExtractFromEveryFile_InTheGivenOrder()
    {
        var cache = createCache();
        var files = new[] { write("b.txt", "second"), write("a.txt", "first") };

        var (values, skipped) = await cache.RefreshAsync(files, noLimit, TestContext.Current.CancellationToken);

        values.Should().Equal("b.txt=second", "a.txt=first");
        skipped.Should().Be(0);
    }

    [Fact]
    public async Task RefreshAsync_Should_NotExtractAgain_When_ContentIsUnchanged()
    {
        var cache = createCache();
        var files = new[] { write("a.txt", "first") };

        await cache.RefreshAsync(files, noLimit, TestContext.Current.CancellationToken);
        var (values, _) = await cache.RefreshAsync(files, noLimit, TestContext.Current.CancellationToken);

        values.Should().Equal("a.txt=first");
        parsed.Should().Equal("a.txt");
    }

    [Fact]
    public async Task RefreshAsync_Should_ExtractAgain_When_ContentChangedButLengthDidNot()
    {
        var cache = createCache();
        var files = new[] { write("a.txt", "first") };

        await cache.RefreshAsync(files, noLimit, TestContext.Current.CancellationToken);
        write("a.txt", "other");
        var (values, _) = await cache.RefreshAsync(files, noLimit, TestContext.Current.CancellationToken);

        values.Should().Equal("a.txt=other");
        parsed.Should().Equal("a.txt", "a.txt");
    }

    [Fact]
    public async Task RefreshAsync_Should_ForgetFilesThatAreNoLongerListed()
    {
        var cache = createCache();
        var first = write("a.txt", "first");
        var second = write("b.txt", "second");

        await cache.RefreshAsync([first, second], noLimit, TestContext.Current.CancellationToken);
        await cache.RefreshAsync([second], noLimit, TestContext.Current.CancellationToken);
        await cache.RefreshAsync([first, second], noLimit, TestContext.Current.CancellationToken);

        // The first file was dropped from the cache when it was not listed, so it is extracted a second time.
        parsed.Should().Equal("a.txt", "b.txt", "a.txt");
    }

    [Fact]
    public async Task RefreshAsync_Should_SkipFilesThatCannotBeRead()
    {
        var cache = createCache();
        var files = new[] { new KnowledgeFile("missing.txt", PathOf("missing.txt")), write("a.txt", "first") };

        var (values, skipped) = await cache.RefreshAsync(files, noLimit, TestContext.Current.CancellationToken);

        values.Should().Equal("a.txt=first");
        skipped.Should().Be(1);
    }

    [Fact]
    public async Task RefreshAsync_Should_SkipFilesOverTheSizeLimit()
    {
        var cache = createCache();
        var files = new[] { write("large.txt", "123456"), write("small.txt", "12345") };

        var (values, skipped) = await cache.RefreshAsync(files, maxFileBytes: 5, TestContext.Current.CancellationToken);

        values.Should().Equal("small.txt=12345");
        skipped.Should().Be(1);
        parsed.Should().Equal("small.txt");
    }

    [Fact]
    public async Task RefreshAsync_Should_Stop_When_CancelledBetweenTwoFiles()
    {
        using var source = new CancellationTokenSource();
        var cache = new FileKnowledgeCache<string>((path, _) =>
        {
            source.Cancel();

            return path;
        });
        var files = new[] { write("a.txt", "first"), write("b.txt", "second") };

        var act = () => cache.RefreshAsync(files, noLimit, source.Token);

        // A cancelled read is not mistaken for a file that cannot be read.
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private FileKnowledgeCache<string> createCache() =>
        new((path, text) =>
        {
            parsed.Add(path);

            return $"{path}={text}";
        });

    private KnowledgeFile write(string name, string content)
    {
        File.WriteAllText(PathOf(name), content);

        return new(name, PathOf(name));
    }
}
