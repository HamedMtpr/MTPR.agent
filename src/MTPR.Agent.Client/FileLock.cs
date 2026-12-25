using System.Diagnostics;

namespace MTPR.Agent.Client;

/// <summary>
/// A file that one process holds at a time, so that the processes of a user take turns at what only one of them may do: a client that looks
/// for a service and starts one when none runs, and a service that works with its data directory. The system takes the file back when
/// its holder ends, however it ended, so a holder that was killed keeps nobody waiting. The file stays when its holder is done with it:
/// if holders deleted it, two processes could each hold a file of the same name.
/// </summary>
public sealed class FileLock : IDisposable
{
    // The system tells nobody when a file is free again, so who waits for it tries again after this time.
    private static readonly TimeSpan pause = TimeSpan.FromMilliseconds(100);

    private readonly FileStream file;

    private FileLock(FileStream file) => this.file = file;

    /// <summary>
    /// Takes a file, and waits for it while somebody else holds it.
    /// </summary>
    /// <param name="path">The file. It is created when it does not exist, with its directory.</param>
    /// <param name="patience">How long to wait for the other holder.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The file, which the caller disposes to give it back.</returns>
    /// <exception cref="TimeoutException">Somebody else still held the file after that time.</exception>
    /// <exception cref="IOException">The file cannot be created.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not write the file.</exception>
    public static async Task<FileLock> TakeAsync(string path, TimeSpan patience, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var full = Path.GetFullPath(path);
        var began = Stopwatch.GetTimestamp();

        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                return new(new FileStream(full, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
            }
            catch (IOException exception) when (File.Exists(full))
            {
                // The file is there and cannot be opened, because somebody else holds it.
                if (Stopwatch.GetElapsedTime(began) >= patience)
                {
                    throw new TimeoutException($"Somebody else holds the file '{full}'. {exception.Message}", exception);
                }
            }

            await Task.Delay(pause, cancellationToken);
        }
    }

    /// <summary>
    /// Gives the file back.
    /// </summary>
    public void Dispose() => file.Dispose();
}
