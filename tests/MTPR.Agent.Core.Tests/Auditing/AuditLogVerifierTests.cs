using System.Text;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Models.Auditing;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Auditing;

public sealed class AuditLogVerifierTests : WorkspaceTestBase
{
    private static readonly DateTimeOffset time = new(2026, 12, 9, 8, 30, 15, TimeSpan.Zero);
    private static readonly byte[] key = Encoding.UTF8.GetBytes("a key that only the host knows");

    [Fact]
    public async Task VerifyAsync_Should_AcceptAnEmptyLog()
    {
        var path = PathOf("empty.jsonl");
        await File.WriteAllTextAsync(path, string.Empty, TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.Should().Be(new AuditVerification(true, 0, string.Empty, null, string.Empty));
    }

    [Fact]
    public async Task VerifyAsync_Should_AcceptALogAsItWasWritten()
    {
        var (path, lastHash) = write(5);

        var actual = await verifyAsync(path);

        actual.Should().Be(new AuditVerification(true, 5, lastHash, null, string.Empty));
    }

    [Fact]
    public async Task VerifyAsync_Should_AcceptALogThatIsStillBeingWritten()
    {
        using var log = new FileAuditLog(Root);
        log.Write(entry(1));

        var actual = await verifyAsync(log.FilePath);

        actual.IsValid.Should().BeTrue();
        actual.LastHash.Should().Be(log.LastHash);
    }

    [Fact]
    public async Task VerifyAsync_Should_NoticeAChangedEntry()
    {
        var (path, _) = write(3);
        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
        var firstHash = hashOf(lines[0]);

        lines[1] = lines[1].Replace("\"index\":2", "\"index\":7", StringComparison.Ordinal);
        await File.WriteAllLinesAsync(path, lines, TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.Should().Be(new AuditVerification(
            false,
            1,
            firstHash,
            2,
            "The entry does not carry the hash of its content; it was changed, or it was written with another key."));
    }

    [Fact]
    public async Task VerifyAsync_Should_NoticeARemovedEntry()
    {
        var (path, _) = write(3);
        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);

        await File.WriteAllLinesAsync(path, [lines[0], lines[2]], TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.IsValid.Should().BeFalse();
        actual.Entries.Should().Be(1);
        actual.InvalidLine.Should().Be(2);
        actual.Problem.Should().Be("The entry has the number 3 where the number 2 is expected; entries were removed, inserted or reordered.");
    }

    [Fact]
    public async Task VerifyAsync_Should_NoticeAnEntryOfAnotherLog_ThatHasTheRightNumber()
    {
        var (path, _) = write(2);
        var (other, _) = write(2);
        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
        var foreign = await File.ReadAllLinesAsync(other, TestContext.Current.CancellationToken);

        // Both logs wrote the same first entry, so the second entry of the other log is made to follow another one.
        var replaced = rehash(foreign[1].Replace(hashOf(foreign[0]), new string('0', 64), StringComparison.Ordinal));

        await File.WriteAllLinesAsync(path, [lines[0], replaced], TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.InvalidLine.Should().Be(2);
        actual.Problem.Should().Be("The entry does not follow the entry before it; an entry was removed, inserted or replaced.");
    }

    [Theory]
    [InlineData("""{"sequence":1,"previous":"" """, "The line is not a complete entry.")]
    [InlineData("not an entry at all", "The line is not a complete entry.")]
    [InlineData("""{"sequence":1,"previous":"","hash":"abc"}""", "The line is not a complete entry.")]
    public async Task VerifyAsync_Should_NoticeALineThatIsNotAnEntry(string line, string expected)
    {
        var path = PathOf("log.jsonl");
        await File.WriteAllTextAsync(path, line + "\n", TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.Should().Be(new AuditVerification(false, 0, string.Empty, 1, expected));
    }

    [Fact]
    public async Task VerifyAsync_Should_NoticeALineWhoseEndWasReplaced()
    {
        var (path, _) = write(1);
        var line = (await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken))[0];

        await File.WriteAllTextAsync(path, line[..^2] + "xx\n", TestContext.Current.CancellationToken);

        (await verifyAsync(path)).Problem.Should().Be("The line is not a complete entry.");
    }

    [Fact]
    public async Task VerifyAsync_Should_NoticeAnEntryThatWasCutOff()
    {
        var (path, _) = write(2);
        var content = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);

        await File.WriteAllTextAsync(path, content[..^20], TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.IsValid.Should().BeFalse();
        actual.Entries.Should().Be(1);
        actual.InvalidLine.Should().Be(2);
        actual.Problem.Should().Be("The line is not a complete entry.");
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"previous":"" """)]
    [InlineData("""{"sequence":"one","previous":"" """)]
    [InlineData("""{"sequence":1.5,"previous":"" """)]
    public async Task VerifyAsync_Should_NoticeAnEntryWithAFittingHash_ThatTheLogDidNotWrite(string content)
    {
        var path = PathOf("log.jsonl");
        await File.WriteAllTextAsync(path, $"{content.TrimEnd()}{AuditHash.Separator}{AuditHash.Of(content.TrimEnd(), null)}{AuditHash.End}\n", TestContext.Current.CancellationToken);

        var actual = await verifyAsync(path);

        actual.Should().Be(new AuditVerification(false, 0, string.Empty, 1, "The entry does not have the form of an entry of the log."));
    }

    [Fact]
    public async Task VerifyAsync_Should_NeedTheKey_ThatTheLogWasWrittenWith()
    {
        string path;

        using (var log = new FileAuditLog(Root, key: key))
        {
            path = log.FilePath;
            log.Write(entry(1));
            log.Write(entry(2));
        }

        var withKey = await AuditLogVerifier.VerifyAsync(path, key, TestContext.Current.CancellationToken);
        var withoutKey = await verifyAsync(path);
        var withAnotherKey = await AuditLogVerifier.VerifyAsync(path, Encoding.UTF8.GetBytes("another key"), TestContext.Current.CancellationToken);

        withKey.IsValid.Should().BeTrue();
        withoutKey.IsValid.Should().BeFalse();
        withAnotherKey.Should().Be(new AuditVerification(
            false,
            0,
            string.Empty,
            1,
            "The entry does not carry the hash of its content; it was changed, or it was written with another key."));
    }

    [Fact]
    public async Task VerifyAsync_Should_NoticeAnEntryThatWasRewrittenWithoutTheKey()
    {
        string path;

        using (var log = new FileAuditLog(Root, key: key))
        {
            path = log.FilePath;
            log.Write(entry(1));
        }

        var line = (await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken))[0];

        // Whoever can write the file can calculate a plain hash, but not the hash of the key.
        await File.WriteAllLinesAsync(path, [rehash(line.Replace("\"index\":1", "\"index\":9", StringComparison.Ordinal))], TestContext.Current.CancellationToken);

        (await AuditLogVerifier.VerifyAsync(path, key, TestContext.Current.CancellationToken)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAsync_Should_Throw_When_ThePathIsBlank_OrTheFileDoesNotExist()
    {
        var blank = () => AuditLogVerifier.VerifyAsync(" ", null, TestContext.Current.CancellationToken);
        var missing = () => AuditLogVerifier.VerifyAsync(PathOf("missing.jsonl"), null, TestContext.Current.CancellationToken);

        await blank.Should().ThrowAsync<ArgumentException>();
        await missing.Should().ThrowAsync<FileNotFoundException>();
    }

    private static Task<AuditVerification> verifyAsync(string path) =>
        AuditLogVerifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

    private (string Path, string LastHash) write(int entries)
    {
        using var log = new FileAuditLog(Root);

        for (var index = 1; index <= entries; index++)
        {
            log.Write(entry(index));
        }

        return (log.FilePath, log.LastHash);
    }

    private static AuditEntry entry(int index) => new(time, "run-1", "tool.called", new JsonObject { ["index"] = index });

    private static string hashOf(string line) => line[^(64 + AuditHash.End.Length)..^AuditHash.End.Length];

    private static string rehash(string line)
    {
        var content = line[..line.LastIndexOf(AuditHash.Separator, StringComparison.Ordinal)];

        return $"{content}{AuditHash.Separator}{AuditHash.Of(content, null)}{AuditHash.End}";
    }
}
