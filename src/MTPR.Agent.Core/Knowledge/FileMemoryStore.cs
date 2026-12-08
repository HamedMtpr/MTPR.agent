using System.Text.Json;
using System.Text.Json.Serialization;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Keeps the memory of the agent in one JSON file. The file is replaced as a whole, so an interrupted write leaves the earlier content.
/// A file that cannot be understood is never overwritten; reading and storing fail until it is repaired or removed.
/// The store is not thread-safe and does not coordinate with other processes; calls must not overlap.
/// </summary>
/// <param name="path">The path of the memory file. The file and its directory are created when the first entry is stored.</param>
/// <param name="maxEntries">The upper bound on kept entries. The oldest entries are dropped first.</param>
public sealed class FileMemoryStore(string path, int maxEntries) : IMemoryStore
{
    private const int currentVersion = 1;
    private const string temporarySuffix = ".tmp";

    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string filePath = resolvePath(path);
    private readonly int limit = validateLimit(maxEntries);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MemoryEntry>> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return [];
        }

        MemoryDocument? document;

        try
        {
            await using var stream = File.OpenRead(filePath);

            document = await JsonSerializer.DeserializeAsync<MemoryDocument>(stream, serializerOptions, cancellationToken);
        }
        catch (JsonException exception)
        {
            throw unreadable(exception.Message, exception);
        }

        return document is { Version: currentVersion } && !document.Entries.Contains(null!)
            ? document.Entries
            : throw unreadable("The file does not contain a memory of a known version.");
    }

    /// <inheritdoc />
    public async Task SaveAsync(MemoryEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var entries = (await ReadAsync(cancellationToken))
            .Where(existing => !replaces(entry, existing))
            .Append(entry)
            .ToList();

        await writeAsync([.. entries.Skip(Math.Max(0, entries.Count - limit))], cancellationToken);
    }

    // A note is identified by its title. The outcome of a run never replaces anything.
    private static bool replaces(MemoryEntry entry, MemoryEntry existing) =>
        entry.Kind == MemoryKind.Note
        && existing.Kind == MemoryKind.Note
        && existing.Title.Equals(entry.Title, StringComparison.OrdinalIgnoreCase);

    private async Task writeAsync(IReadOnlyList<MemoryEntry> entries, CancellationToken cancellationToken)
    {
        var temporary = $"{filePath}{temporarySuffix}";

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, new MemoryDocument(currentVersion, entries), serializerOptions, cancellationToken);
        }

        File.Move(temporary, filePath, overwrite: true);
    }

    private InvalidDataException unreadable(string reason, Exception? cause = null) =>
        new($"The memory file '{filePath}' cannot be understood: {reason}", cause);

    private static string resolvePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return Path.GetFullPath(path);
    }

    private static int validateLimit(int maxEntries)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);

        return maxEntries;
    }
}
