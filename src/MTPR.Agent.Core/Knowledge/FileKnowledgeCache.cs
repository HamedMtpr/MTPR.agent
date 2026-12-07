using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Keeps what was extracted from files and extracts again only from files whose content changed.
/// Every refresh reads the files, so that a change is never missed; the extraction is what the cache saves.
/// The cache is not thread-safe; refreshes must not overlap.
/// </summary>
/// <param name="parse">Extracts the knowledge of one file from its path and its text.</param>
internal sealed class FileKnowledgeCache<T>(Func<string, string, T> parse)
{
    private Dictionary<string, CachedFile> entries = new(StringComparer.Ordinal);

    /// <returns>The knowledge of every file that could be read, in the given order, and the number of files that were skipped.</returns>
    public async Task<(IReadOnlyList<T> Values, int Skipped)> RefreshAsync(
        IReadOnlyList<KnowledgeFile> files,
        long maxFileBytes,
        CancellationToken cancellationToken)
    {
        var current = new Dictionary<string, CachedFile>(StringComparer.Ordinal);
        List<T> values = [];

        foreach (var file in files)
        {
            var text = await readAsync(file.FullPath, maxFileBytes, cancellationToken);

            if (text is null)
            {
                continue;
            }

            var hash = Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(text.AsSpan())));
            var entry = entries.TryGetValue(file.Path, out var cached) && cached.Hash == hash
                ? cached
                : new CachedFile(hash, parse(file.Path, text));

            current[file.Path] = entry;
            values.Add(entry.Value);
        }

        entries = current;

        return (values, files.Count - values.Count);
    }

    /// <returns>The text, or <see langword="null"/> for a file that is too large or cannot be read.</returns>
    private static async Task<string?> readAsync(string fullPath, long maxFileBytes, CancellationToken cancellationToken)
    {
        try
        {
            return new FileInfo(fullPath).Length > maxFileBytes
                ? null
                : await File.ReadAllTextAsync(fullPath, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A file that disappeared or is locked must not make the whole index unusable.
            return null;
        }
    }

    private sealed record CachedFile(string Hash, T Value);
}
