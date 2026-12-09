using System.Text.Json;
using MTPR.Agent.Core.Models.Auditing;

namespace MTPR.Agent.Core.Auditing;

/// <summary>
/// Checks that the file of an audit log is complete and unchanged: every line carries the hash of its own content,
/// the hash of the line before it, and the next number.
/// </summary>
public static class AuditLogVerifier
{
    private const int hashCharacters = 64;

    /// <summary>
    /// Verifies a log file.
    /// </summary>
    /// <param name="path">The path of the log file.</param>
    /// <param name="key">The secret that the log was written with, or <see langword="null"/> when it was written without one.</param>
    /// <param name="cancellationToken">Token used to cancel the verification.</param>
    /// <returns>Whether the log is in order, and otherwise the first line that is not.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static async Task<AuditVerification> VerifyAsync(string path, byte[]? key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var previous = string.Empty;
        var entries = 0;

        // The file is only read and may still be written, so a log can be verified while the agent works.
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var problem = findProblem(line, entries + 1, previous, key, out var hash);

            if (problem is not null)
            {
                return new(false, entries, previous, entries + 1, problem);
            }

            previous = hash;
            entries++;
        }

        return new(true, entries, previous, null, string.Empty);
    }

    /// <returns>What is wrong with the line, or <see langword="null"/> when it is in order.</returns>
    private static string? findProblem(string line, int number, string previous, byte[]? key, out string hash)
    {
        var separator = line.LastIndexOf(AuditHash.Separator, StringComparison.Ordinal);

        hash = separator < 0 ? string.Empty : line[(separator + AuditHash.Separator.Length)..];

        if (hash.Length != hashCharacters + AuditHash.End.Length || !hash.EndsWith(AuditHash.End, StringComparison.Ordinal))
        {
            return "The line is not a complete entry.";
        }

        hash = hash[..hashCharacters];

        if (AuditHash.Of(line[..separator], key) != hash)
        {
            return "The entry does not carry the hash of its content; it was changed, or it was written with another key.";
        }

        long sequence;
        string? before;

        try
        {
            using var document = JsonDocument.Parse(line);

            sequence = document.RootElement.GetProperty("sequence").GetInt64();
            before = document.RootElement.GetProperty("previous").GetString();
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return "The entry does not have the form of an entry of the log.";
        }

        if (sequence != number)
        {
            return $"The entry has the number {sequence} where the number {number} is expected; entries were removed, inserted or reordered.";
        }

        return before == previous
            ? null
            : "The entry does not follow the entry before it; an entry was removed, inserted or replaced.";
    }
}
