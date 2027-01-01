using System.Globalization;
using System.Security.Cryptography;

namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Identifies what a file contains, so that two moments can be compared without keeping the content of the first one.
/// </summary>
internal static class ContentIdentity
{
    /// <summary>
    /// Identifies a file that does not exist.
    /// </summary>
    public const string Missing = "missing";

    private const long maxHashedBytes = 4 * 1024 * 1024;

    /// <returns>
    /// The hash of the content. A file that is too large to be read for this is identified by its length and the time of its last change,
    /// and a file that does not exist by a word of its own.
    /// </returns>
    public static string Of(string path)
    {
        var file = new FileInfo(path);

        if (!file.Exists)
        {
            return Missing;
        }

        return file.Length > maxHashedBytes
            ? string.Create(CultureInfo.InvariantCulture, $"{file.Length} bytes of {file.LastWriteTimeUtc.Ticks}")
            : HashOf(path);
    }

    /// <summary>
    /// Identifies a file by nothing but its content, whatever its length is. Whoever writes the same content again changes the time of the file,
    /// and not what it contains.
    /// </summary>
    /// <returns>The hash of the content, or <see cref="Missing"/> for a file that does not exist.</returns>
    public static string OfWhole(string path) => File.Exists(path) ? HashOf(path) : Missing;

    /// <summary>
    /// Reads a file for its hash also while another program has it open for writing: an editor and a build server keep files of a workspace open.
    /// </summary>
    /// <returns>The hash of the whole content, whatever its length is.</returns>
    public static string HashOf(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
