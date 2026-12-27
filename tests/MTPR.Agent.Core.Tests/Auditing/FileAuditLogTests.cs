using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Models.Auditing;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Auditing;

public sealed class FileAuditLogTests : WorkspaceTestBase
{
    private static readonly DateTimeOffset time = new(2026, 12, 9, 8, 30, 15, 123, TimeSpan.Zero);

    [Fact]
    public void Constructor_Should_CreateTheDirectoryAndAFileOfItsOwn()
    {
        var directory = PathOf(Path.Combine("logs", "audit"));

        using var first = new FileAuditLog(directory, new FixedTimeProvider(time));
        using var second = new FileAuditLog(directory, new FixedTimeProvider(time));

        Path.GetDirectoryName(first.FilePath).Should().Be(directory);
        Path.GetFileName(first.FilePath).Should().MatchRegex(@"^audit-20261209T083015123Z-[0-9a-f]{32}\.jsonl$");
        second.FilePath.Should().NotBe(first.FilePath);
        File.Exists(first.FilePath).Should().BeTrue();
        first.LastHash.Should().BeEmpty();
    }

    [Fact]
    public async Task Write_Should_AddOneLinePerEntry_ThatCarriesItsNumberAndTheHashOfTheEntryBefore()
    {
        string path;
        string lastHash;

        using (var log = new FileAuditLog(Root))
        {
            path = log.FilePath;
            log.Write(new(time, "run-1", "tool.called", new JsonObject { ["tool"] = "read_file", ["durationMs"] = 12 }));
            log.Write(new(time.AddSeconds(1), "run-1", "run.completed", new JsonObject { ["status"] = "Succeeded", ["note"] = "\"quoted\" \u00e9" }));
            lastHash = log.LastHash;
        }

        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);

        lines.Should().HaveCount(2);
        var first = JsonElement.Parse(lines[0]);
        var second = JsonElement.Parse(lines[1]);

        first.GetProperty("sequence").GetInt32().Should().Be(1);
        first.GetProperty("time").GetString().Should().Be("2026-12-09T08:30:15.1230000Z");
        first.GetProperty("run").GetString().Should().Be("run-1");
        first.GetProperty("kind").GetString().Should().Be("tool.called");
        first.GetProperty("data").GetRawText().Should().Be("""{"tool":"read_file","durationMs":12}""");
        first.GetProperty("previous").GetString().Should().BeEmpty();
        first.GetProperty("hash").GetString().Should().MatchRegex("^[0-9a-f]{64}$");
        second.GetProperty("sequence").GetInt32().Should().Be(2);
        second.GetProperty("previous").GetString().Should().Be(first.GetProperty("hash").GetString());
        second.GetProperty("data").GetProperty("note").GetString().Should().Be("\"quoted\" \u00e9");
        second.GetProperty("hash").GetString().Should().Be(lastHash);

        // The file is written for people as well: no character is replaced by an escape sequence unless JSON needs it.
        lines[1].Should().Contain("{\"status\":\"Succeeded\",\"note\":\"\\\"quoted\\\" \u00e9\"}");
        (await AuditLogVerifier.VerifyAsync(path, null, TestContext.Current.CancellationToken))
            .Should().Be(new AuditVerification(true, 2, lastHash, null, string.Empty));
    }

    [Fact]
    public async Task Write_Should_PutEveryEntryOnTheDiskAtOnce()
    {
        using var log = new FileAuditLog(Root);

        log.Write(new(time, "run-1", "run.started", []));

        // The file is read while the log is still open, as a reader of a crashed process would find it.
        await using var stream = new FileStream(log.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);

        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).Should().EndWith("\"}\n").And.Contain("\"kind\":\"run.started\"");
    }

    [Fact]
    public async Task Write_Should_KeepTheEntriesOfConcurrentWritersInOneChain()
    {
        string path;

        using (var log = new FileAuditLog(Root))
        {
            path = log.FilePath;

            await Task.WhenAll(Enumerable.Range(0, 8).Select(writer => Task.Run(
                () =>
                {
                    for (var index = 0; index < 25; index++)
                    {
                        log.Write(new(time, $"run-{writer}", "tool.called", new JsonObject { ["index"] = index }));
                    }
                },
                TestContext.Current.CancellationToken)));
        }

        var actual = await AuditLogVerifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        actual.IsValid.Should().BeTrue(actual.Problem);
        actual.Entries.Should().Be(200);
    }

    [Fact]
    public void Write_Should_Throw_When_TheLogIsClosed_AndLeaveTheChainWhereItWas()
    {
        var log = new FileAuditLog(Root);

        log.Write(new(time, "run-1", "run.started", []));
        var hash = log.LastHash;
        log.Dispose();

        var act = () => log.Write(new(time, "run-1", "run.completed", []));

        act.Should().Throw<ObjectDisposedException>();
        log.LastHash.Should().Be(hash);

        // Whoever writes to a closed log makes a mistake. The log itself lacks nothing of what happened while it was open.
        log.Failure.Should().BeNull();
    }

    [Fact]
    public void Dispose_Should_DoNothing_When_TheLogIsClosedAlready()
    {
        var log = new FileAuditLog(Root);

        log.Dispose();
        var act = log.Dispose;

        act.Should().NotThrow();
    }

    [Fact]
    public void Dispose_Should_LeaveNoFile_When_TheLogHasNoEntry()
    {
        var log = new FileAuditLog(Root);
        var act = () => log.Write(new(time, "run-1", "run.started", new JsonObject { ["number"] = double.NaN }));

        act.Should().Throw<IOException>();
        File.Exists(log.FilePath).Should().BeTrue();
        log.Dispose();

        File.Exists(log.FilePath).Should().BeFalse();
    }

    [Fact]
    public async Task Dispose_Should_NotFail_When_SomebodyReadsTheEmptyFile()
    {
        var log = new FileAuditLog(Root);

        await using var reader = new FileStream(log.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var close = log.Dispose;

        close.Should().NotThrow();

        // Windows keeps a file that another program holds open, and the other systems remove its name at once.
        File.Exists(log.FilePath).Should().Be(OperatingSystem.IsWindows());
    }

    [Fact]
    public async Task Write_Should_SayWhichEntryIsMissing_AndRememberTheFirstOne()
    {
        string path;
        string lastHash;

        using (var log = new FileAuditLog(Root))
        {
            path = log.FilePath;
            log.Write(new(time, "run-1", "run.started", []));
            log.Failure.Should().BeNull();

            // JSON has no number for these values, so the entries can be written on no system.
            var command = () => log.Write(new(time, "run-1", "command.executed", new JsonObject { ["exitCode"] = double.NaN }));
            var tool = () => log.Write(new(time, "run-1", "tool.called", new JsonObject { ["durationMs"] = double.PositiveInfinity }));

            var first = command.Should().Throw<IOException>().WithMessage("The entry 'command.executed' could not be written to the audit log: *").Which;
            var second = tool.Should().Throw<IOException>().WithMessage("The entry 'tool.called' could not be written to the audit log: *").Which;

            log.Write(new(time, "run-1", "run.completed", []));
            lastHash = log.LastHash;

            // The entries after the missing one are still written, and the log goes on saying that it lacks an entry.
            log.Failure.Should().BeSameAs(first).And.NotBeSameAs(second);
            first.InnerException.Should().BeOfType<ArgumentException>().Which.Message.Should().NotBeEmpty();
            first.Message.Should().EndWith(first.InnerException!.Message);
        }

        (await AuditLogVerifier.VerifyAsync(path, null, TestContext.Current.CancellationToken))
            .Should().Be(new AuditVerification(true, 2, lastHash, null, string.Empty));
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task Write_Should_Throw_When_TheDiskRefusesAnEntry_AndNotWriteThatEntryLater()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a program from writing to a part of a file that another one locked.");

        string path;
        string lastHash;

        using (var log = new FileAuditLog(Root))
        {
            path = log.FilePath;
            log.Write(new(time, "run-1", "run.started", []));
            var hash = log.LastHash;

            await using (var held = holdTheEndOf(path))
            {
                var act = () => log.Write(new(time, "run-1", "tool.called", []));

                act.Should().Throw<IOException>().Which.Should().BeSameAs(log.Failure);
                log.LastHash.Should().Be(hash);
            }

            log.Write(new(time, "run-1", "run.completed", []));
            lastHash = log.LastHash;
        }

        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);

        lines.Select(line => JsonElement.Parse(line).GetProperty("kind").GetString()).Should().Equal("run.started", "run.completed");
        (await AuditLogVerifier.VerifyAsync(path, null, TestContext.Current.CancellationToken))
            .Should().Be(new AuditVerification(true, 2, lastHash, null, string.Empty));
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task Dispose_Should_CloseTheLog_When_TheDiskStillRefusesItsLastEntry()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a program from writing to a part of a file that another one locked.");

        var log = new FileAuditLog(Root);

        log.Write(new(time, "run-1", "run.started", []));

        await using (var held = holdTheEndOf(log.FilePath))
        {
            var refused = () => log.Write(new(time, "run-1", "tool.called", []));
            var close = log.Dispose;

            refused.Should().Throw<IOException>();
            close.Should().NotThrow();
        }

        (await AuditLogVerifier.VerifyAsync(log.FilePath, null, TestContext.Current.CancellationToken))
            .Should().Be(new AuditVerification(true, 1, log.LastHash, null, string.Empty));
    }

    [Fact]
    public async Task Write_Should_TakeAwayThePartOfAnEntry_ThatAFailedWriteLeft()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows lets nobody else write to the file of an open log.");

        using var log = new FileAuditLog(Root);

        log.Write(new(time, "run-1", "run.started", []));

        // A disk that gets full takes the beginning of an entry. The next entry is a shorter one, so it does not cover what is left.
        await File.AppendAllTextAsync(log.FilePath, $"{{\"sequence\":2,\"data\":\"{new string('x', 2000)}", TestContext.Current.CancellationToken);
        log.Write(new(time, "run-1", "run.completed", []));

        (await AuditLogVerifier.VerifyAsync(log.FilePath, null, TestContext.Current.CancellationToken))
            .Should().Be(new AuditVerification(true, 2, log.LastHash, null, string.Empty));
    }

    [Fact]
    public async Task Dispose_Should_TakeAwayThePartOfAnEntry_ThatAFailedWriteLeft()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows lets nobody else write to the file of an open log.");

        var log = new FileAuditLog(Root);

        log.Write(new(time, "run-1", "run.started", []));

        // No entry follows the one that the disk took only in part, such as when the run stops at it.
        await File.AppendAllTextAsync(log.FilePath, "{\"sequence\":2,\"data\":\"xxx", TestContext.Current.CancellationToken);
        log.Dispose();

        (await AuditLogVerifier.VerifyAsync(log.FilePath, null, TestContext.Current.CancellationToken))
            .Should().Be(new AuditVerification(true, 1, log.LastHash, null, string.Empty));
    }

    [Fact]
    public void Members_Should_Throw_When_AnArgumentIsMissing()
    {
        using var log = new FileAuditLog(Root);

        var directory = () => new FileAuditLog(" ");
        var entry = () => log.Write(null!);

        directory.Should().Throw<ArgumentException>();
        entry.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void NullAuditLog_Should_KeepNothing()
    {
        var act = () => NullAuditLog.Instance.Write(new(time, "run-1", "run.started", []));

        act.Should().NotThrow();
        NullAuditLog.Instance.Should().BeSameAs(NullAuditLog.Instance);
    }

    /// <summary>
    /// Does what another program, such as a backup, may do to a log that is still being written: it reads the file, and holds its end while it does.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static FileStream holdTheEndOf(string path)
    {
        FileStream held = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        held.Lock(held.Length, 1 << 20);

        return held;
    }
}
