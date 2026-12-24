using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class FileLockTests : UnitTest, IDisposable
{
    private static readonly TimeSpan longestWait = TimeSpan.FromMinutes(2);

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-lock-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Turn => Path.Combine(root, "directory", "turn.lock");

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task Take_Should_HoldTheFile_UntilItIsGivenBack()
    {
        var first = await FileLock.TakeAsync(Turn, TimeSpan.Zero, Token);
        var second = () => FileLock.TakeAsync(Turn, TimeSpan.Zero, Token);

        // The reason of the system is told as well, in case that the file cannot be opened for another reason than a holder.
        (await second.Should().ThrowAsync<TimeoutException>())
            .WithMessage($"Somebody else holds the file '{Turn}'. *")
            .WithInnerException<IOException>();

        first.Dispose();

        // The file stays, so that everybody who waits for it waits for the same file.
        File.Exists(Turn).Should().BeTrue();

        using var next = await FileLock.TakeAsync(Turn, longestWait, Token);
    }

    [Fact]
    public async Task Take_Should_WaitForTheHolder()
    {
        var first = await FileLock.TakeAsync(Turn, TimeSpan.Zero, Token);

        // The first attempt is made before the method returns, so it has failed when the file is given back.
        var waiting = FileLock.TakeAsync(Turn, longestWait, Token);

        waiting.IsCompleted.Should().BeFalse();

        first.Dispose();

        using var second = await waiting.WaitAsync(longestWait, Token);
        var third = () => FileLock.TakeAsync(Turn, TimeSpan.Zero, Token);

        await third.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Take_Should_EndTheWait_WhenItIsCancelled()
    {
        using var holder = await FileLock.TakeAsync(Turn, TimeSpan.Zero, Token);
        using CancellationTokenSource cancellation = new();
        var waiting = FileLock.TakeAsync(Turn, longestWait, cancellation.Token);

        await cancellation.CancelAsync();

        var wait = () => waiting;
        var late = () => FileLock.TakeAsync(Path.Combine(root, "free.lock"), longestWait, cancellation.Token);

        await wait.Should().ThrowAsync<OperationCanceledException>();
        await late.Should().ThrowAsync<OperationCanceledException>();
        File.Exists(Path.Combine(root, "free.lock")).Should().BeFalse();
    }

    [Fact]
    public async Task Take_Should_NotWaitForAFileThatCannotBeCreated()
    {
        // No system takes a name of this length, so there is no file that anybody could hold.
        var tooLong = () => FileLock.TakeAsync(Path.Combine(root, new string('a', 300)), longestWait, Token);
        var directory = () => FileLock.TakeAsync(Path.GetDirectoryName(Turn)!, longestWait, Token);
        var unnamed = () => FileLock.TakeAsync(" ", longestWait, Token);

        Directory.CreateDirectory(Path.GetDirectoryName(Turn)!);

        await tooLong.Should().ThrowAsync<IOException>();
        await directory.Should().ThrowAsync<UnauthorizedAccessException>();
        await unnamed.Should().ThrowAsync<ArgumentException>();
    }
}
