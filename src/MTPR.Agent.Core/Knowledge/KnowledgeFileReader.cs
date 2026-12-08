namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Reads the text of a file for an index. A file that cannot be used is skipped instead of failing the index.
/// </summary>
internal static class KnowledgeFileReader
{
    /// <returns>The text, or <see langword="null"/> for a file that is too large or cannot be read.</returns>
    public static async Task<string?> ReadAsync(string fullPath, long maxFileBytes, CancellationToken cancellationToken)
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
}
