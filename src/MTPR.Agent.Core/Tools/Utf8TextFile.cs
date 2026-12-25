using System.Text;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// The text of a UTF-8 file together with its byte order mark, so that a changed text is written back in the form of the file.
/// </summary>
internal sealed class Utf8TextFile
{
    private static readonly UTF8Encoding strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly byte[] preamble;

    private Utf8TextFile(string text, byte[] preamble, string identity)
    {
        Text = text;
        Identity = identity;
        this.preamble = preamble;
    }

    /// <summary>
    /// Gets the text of the file without its byte order mark.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the <see cref="ContentIdentity"/> of the file. A different one later says that somebody changed the file since it was read.
    /// </summary>
    public string Identity { get; }

    /// <returns>The file, or <see langword="null"/> when its content is not UTF-8 text.</returns>
    public static async Task<Utf8TextFile?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        // It is taken before the text, so that a change between the two is noticed later instead of being taken for what was read.
        var identity = ContentIdentity.Of(path);
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var length = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;

        try
        {
            return new(strictUtf8.GetString(bytes, length, bytes.Length - length), bytes[..length], identity);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>
    /// Replaces the text of the file and keeps its byte order mark.
    /// </summary>
    public Task WriteAsync(string path, string text, CancellationToken cancellationToken) =>
        File.WriteAllBytesAsync(path, [.. preamble, .. strictUtf8.GetBytes(text)], cancellationToken);
}
