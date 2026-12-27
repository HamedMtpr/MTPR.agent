using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Auditing;

/// <summary>
/// Writes the audit log to a file of its own, one JSON object per line, with the time of every entry in UTC. An entry is on the disk before the call returns.
/// Every entry carries its number, the hash of the entry before it and the hash of its own content,
/// so that a changed, removed or inserted entry is noticed when the file is verified.
/// </summary>
public sealed class FileAuditLog : IAuditLog, IDisposable
{
    // People read the log as well: quotation marks and the letters of every script are written as they are, not as escape sequences.
    private static readonly JsonSerializerOptions readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly Lock gate = new();
    private readonly FileStream stream;
    private readonly byte[]? key;
    private long sequence;
    private long end;

    /// <summary>
    /// Creates a new log file in a directory. The directory is created when it does not exist.
    /// </summary>
    /// <param name="directory">The directory of the audit logs. It should lie outside of every workspace, where the agent cannot change it.</param>
    /// <param name="timeProvider">The clock that names the file; the system clock when omitted.</param>
    /// <param name="key">
    /// A secret that the hashes are calculated with. Without it, whoever can rewrite the whole file can also rewrite its hashes;
    /// with it, only someone who has the key can.
    /// </param>
    public FileAuditLog(string directory, TimeProvider? timeProvider = null, byte[]? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        var created = (timeProvider ?? TimeProvider.System).GetUtcNow().ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);

        Directory.CreateDirectory(directory);
        FilePath = Path.Combine(Path.GetFullPath(directory), $"audit-{created}-{Guid.NewGuid():N}.jsonl");

        // Without a buffer: what the disk refused is not kept, so neither the next entry nor the closing of the log writes it later.
        stream = new(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read, bufferSize: 0);
        this.key = key;
    }

    /// <summary>
    /// Gets the absolute path of the log file.
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    /// Gets the hash of the last entry that was written; empty before the first one.
    /// A host that keeps it somewhere else can later show that the log is complete up to its end.
    /// </summary>
    public string LastHash { get; private set; } = string.Empty;

    /// <inheritdoc />
    public Exception? Failure { get; private set; }

    /// <inheritdoc />
    public void Write(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        lock (gate)
        {
            try
            {
                append(entry);
            }
            catch (Exception exception) when (exception is not ObjectDisposedException)
            {
                // Whoever reads that a run failed for this reason learns that it was the audit log, and which entry is missing in it.
                IOException failure = new($"The entry '{entry.Kind}' could not be written to the audit log: {exception.Message}", exception);

                Failure ??= failure;

                throw failure;
            }
        }
    }

    /// <summary>
    /// Closes the log file. What a failed write left of its entry is removed first, so that the file ends with its last complete entry.
    /// A file without an entry is removed as a whole: it says nothing, and it is what a run leaves that did not start.
    /// </summary>
    public void Dispose()
    {
        lock (gate)
        {
            try
            {
                stream.SetLength(end);
                stream.Dispose();

                if (end == 0)
                {
                    File.Delete(FilePath);
                }
            }
            catch (Exception)
            {
                // The log is closed already, another program holds the empty file, or the disk that refused an entry refuses this as well.
                // The verification of the log then names the incomplete line at its end, and every entry before it still counts.
            }
            finally
            {
                stream.Dispose();
            }
        }
    }

    private static string text(string value) => JsonSerializer.Serialize(value, readable);

    private void append(AuditEntry entry)
    {
        var content = string.Create(
            CultureInfo.InvariantCulture,
            $"{{\"sequence\":{sequence + 1},\"time\":{text(entry.Time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture))},\"run\":{text(entry.Run)},\"kind\":{text(entry.Kind)},\"data\":{entry.Data.ToJsonString(readable)},\"previous\":\"{LastHash}\"");
        var hash = AuditHash.Of(content, key);

        // A write that failed may have left the beginning of its entry, such as on a disk that got full. The next entry takes its place.
        stream.SetLength(end);
        stream.Write(Encoding.UTF8.GetBytes($"{content}{AuditHash.Separator}{hash}{AuditHash.End}\n"));
        stream.Flush(flushToDisk: true);

        // The entry counts only when it is on the disk; a failed write leaves the chain where it was.
        sequence++;
        end = stream.Position;
        LastHash = hash;
    }
}
